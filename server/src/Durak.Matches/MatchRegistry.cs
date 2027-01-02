using System.Security.Cryptography;
using Durak.Contracts;
using Durak.Domain;
using Microsoft.Extensions.Logging;

namespace Durak.Matches;

public sealed partial class MatchRegistry(IPlayerMessenger messenger, IMatchLog log, IMatchResults results, TimeProvider time, MatchOptions options, ILogger<MatchRegistry> logger) : IDisposable
{
    private const int SeatsPerMatch = 2;

    private static readonly object NoConnection = new();

    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _restoring = new(1);
    private readonly Dictionary<PlayerId, MatchHost> _matches = [];

    public Guid? FindMatch(PlayerId player)
    {
        lock (_gate)
        {
            return _matches.GetValueOrDefault(player) is { IsOver: false } match ? match.Id : null;
        }
    }

    public bool IsInTutorial(PlayerId player)
    {
        return Find(player) is { IsOver: false, IsTutorial: true };
    }

    public void AbandonTutorial(PlayerId player)
    {
        if (Find(player) is { IsTutorial: true } match)
        {
            match.Abandon();
        }
    }

    public bool TryRejoin(Participant participant)
    {
        ArgumentNullException.ThrowIfNull(participant);

        lock (_gate)
        {
            return _matches.TryGetValue(participant.Player, out var match) && match.TryRejoin(participant);
        }
    }

    public void Start(MatchTable table, params SeatedPlayer[] seated)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(seated);

        Start(table, seated, CreateSeed());
    }

    public void StartTutorial(MatchTable table, SeatedPlayer player)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(player);

        Start(table, [player], Tutorial.CreateSeed());
    }

    public async Task RestoreAsync(PlayerId player, CancellationToken cancellationToken)
    {
        while (FindMatch(player) is null && await log.FindUnfinishedAsync(player, cancellationToken) is { } stored)
        {
            // Both players of a match often return at the same moment, and only one copy of it may run.
            // One lock for all players, so nothing under it waits longer than its own sign-in: a driver can take half a minute to notice a cancellation.
            await _restoring.WaitAsync(cancellationToken);
            try
            {
                if (FindMatch(player) is not null || await TryRestoreAsync(stored, cancellationToken))
                {
                    return;
                }
            }
            finally
            {
                _restoring.Release();
            }
        }
    }

    public void Execute(PlayerId player, MatchCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (Find(player) is not { } match || !match.TryPost(player, command))
        {
            var reply = new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.GameFinished);
            messenger.Send(player, new Envelope(MessageType.CommandReply, command.RequestId, ProtocolSerializer.Serialize(reply)));
        }
    }

    public void Disconnect(Participant participant)
    {
        ArgumentNullException.ThrowIfNull(participant);

        Find(participant.Player)?.Disconnect(participant);
    }

    public void Leave(Participant participant)
    {
        ArgumentNullException.ThrowIfNull(participant);

        Find(participant.Player)?.Leave(participant);
    }

    public void TakeSeat(Participant participant, Guid matchId)
    {
        ArgumentNullException.ThrowIfNull(participant);

        if (Find(participant.Player) is { } match && match.Id == matchId)
        {
            match.TakeSeat(participant);
        }
    }

    public void Concede(PlayerId player, Guid matchId)
    {
        if (Find(player) is { } match && match.Id == matchId)
        {
            match.Concede(player);
        }
    }

    public void Dispose()
    {
        _restoring.Dispose();
    }

    private MatchHost? Find(PlayerId player)
    {
        lock (_gate)
        {
            return _matches.GetValueOrDefault(player);
        }
    }

    private void Start(MatchTable table, SeatedPlayer[] seated, byte[] seed)
    {
        PlayerId[] players = [.. seated.Select(player => player.Participant.Player)];
        var match = Create(table, seated, players, seed);
        Task[] previous;
        lock (_gate)
        {
            previous = [.. players.Select(_matches.GetValueOrDefault).OfType<MatchHost>().Select(ended => ended.Ended)];
            foreach (var player in players)
            {
                _matches[player] = match;
            }
        }

        _ = RunAsync(match, players, async () =>
        {
            // A previous match may still be sending its last update.
            await Task.WhenAll(previous);

            LogStarted(match.Id, IdsOf(players));
            return await match.RunAsync();
        });
    }

    private MatchHost Create(MatchTable table, SeatedPlayer[] seated, PlayerId[] players, byte[] seed)
    {
        var bots = Enumerable.Range(players.Length, SeatsPerMatch - players.Length).Select(_ => new PlayerId(Guid.NewGuid()));
        return Create(Guid.NewGuid(), table, DurakGame.Create([.. players, .. bots], new SeededRandomSource(seed)), seed, seated);
    }

    private MatchHost Create(Guid id, MatchTable table, DurakGame game, byte[] seed, SeatedPlayer[] seated)
    {
        return new MatchHost(id, table, game, seed, seated, messenger, log, time, options, botPace: new SeededRandomSource(CreateSeed()));
    }

    private async Task<bool> TryRestoreAsync(StoredMatch stored, CancellationToken cancellationToken)
    {
        var (id, _, _, seats, _) = stored.Header;
        if (stored.Replay() is not { } game)
        {
            await VoidAsync(stored, $"its log of rules version {stored.RulesVersion} does not replay", cancellationToken);
            return false;
        }

        if (game.GetViewFor(game.Seats[0]).Phase == GamePhase.Finished)
        {
            _ = results.RecordAsync(MatchResult.Of(id, game, seats, time.GetUtcNow()));
            return true;
        }

        PlayerId[] players = [.. seats.OfType<PlayerId>()];
        if (stored.IsSuperseded || players.Any(player => FindMatch(player) is not null))
        {
            await VoidAsync(stored, "one of its players has moved on to another match", cancellationToken);
            return false;
        }

        var version = stored.StateVersion + 1;
        return await WriteAsync(token => log.TryTakeOverAsync(id, version, token), cancellationToken) && TryResume(stored, players, game, version);
    }

    private async Task VoidAsync(StoredMatch stored, string reason, CancellationToken cancellationToken)
    {
        if (await WriteAsync(token => log.TryVoidAsync(stored.Header.MatchId, stored.StateVersion + 1, token), cancellationToken) is not { } refunded)
        {
            return;
        }

        LogVoided(stored.Header.MatchId, stored.StateVersion, reason);
        foreach (var (player, profile) in refunded)
        {
            messenger.Send(player, profile.ToEnvelope());
        }
    }

    private static async Task<T> WriteAsync<T>(Func<CancellationToken, Task<T>> write, CancellationToken cancellationToken)
    {
        // A token calls its listeners one by one, the latest first, and a driver can block in its own. Linked before the wait starts, the driver hears of the cancellation after it.
        var driver = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var written = await write(driver.Token).WaitAsync(cancellationToken);

        // Not a using: when the wait ends first, disposing could keep the cancellation from the abandoned write.
        driver.Dispose();
        return written;
    }

    private bool TryResume(StoredMatch stored, PlayerId[] players, DurakGame game, int version)
    {
        var (id, seed, _, _, table) = stored.Header;
        var match = Create(id, table, game, seed, [.. players.Select(player => new SeatedPlayer(new Participant(player, NoConnection), stored.Profiles[player]))]);
        lock (_gate)
        {
            if (players.Any(player => _matches.GetValueOrDefault(player) is { IsOver: false }))
            {
                return false;
            }

            foreach (var player in players)
            {
                _matches[player] = match;
            }
        }

        LogResumed(match.Id, IdsOf(players), version);
        _ = RunAsync(match, players, () => match.ResumeAsync(version));
        return true;
    }

    private static byte[] CreateSeed()
    {
        return RandomNumberGenerator.GetBytes(SeededRandomSource.SeedLength);
    }

    private static Guid[] IdsOf(PlayerId[] players)
    {
        return [.. players.Select(player => player.Value)];
    }

    private async Task RunAsync(MatchHost match, PlayerId[] players, Func<Task<MatchResult?>> play)
    {
        MatchResult? result;
        try
        {
            result = await play();
        }
        catch (Exception exception)
        {
            LogFailed(exception, match.Id, IdsOf(players), match.StateVersion);
            foreach (var player in Release(match, players))
            {
                messenger.Disconnect(player);
            }

            return;
        }

        Release(match, players);
        if (result is null)
        {
            LogAbandoned(match.Id, IdsOf(players), match.StateVersion);
            return;
        }

        LogFinished(match.Id, IdsOf(players), match.StateVersion);
        await results.RecordAsync(result);
    }

    private PlayerId[] Release(MatchHost match, PlayerId[] players)
    {
        lock (_gate)
        {
            PlayerId[] released = [.. players.Where(player => _matches.GetValueOrDefault(player) == match)];
            foreach (var player in released)
            {
                _matches.Remove(player);
            }

            return released;
        }
    }

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of players {PlayerIds} started")]
    private partial void LogStarted(Guid matchId, Guid[] playerIds);

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of players {PlayerIds} goes on from its log at version {StateVersion}")]
    private partial void LogResumed(Guid matchId, Guid[] playerIds, int stateVersion);

    [LoggerMessage(LogLevel.Warning, "Match {MatchId} is void at version {StateVersion}: {Reason}")]
    private partial void LogVoided(Guid matchId, int stateVersion, string reason);

    [LoggerMessage(LogLevel.Information, "Tutorial match {MatchId} of players {PlayerIds} is void at version {StateVersion}: its player has left it")]
    private partial void LogAbandoned(Guid matchId, Guid[] playerIds, int stateVersion);

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of players {PlayerIds} finished at version {StateVersion}")]
    private partial void LogFinished(Guid matchId, Guid[] playerIds, int stateVersion);

    [LoggerMessage(LogLevel.Error, "Match {MatchId} of players {PlayerIds} failed at version {StateVersion}")]
    private partial void LogFailed(Exception exception, Guid matchId, Guid[] playerIds, int stateVersion);
}
