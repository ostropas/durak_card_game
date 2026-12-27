using System.Security.Cryptography;
using Durak.Contracts;
using Durak.Domain;
using Microsoft.Extensions.Logging;

namespace Durak.Matches;

public sealed partial class MatchRegistry(IPlayerMessenger messenger, TimeProvider time, MatchOptions options, ILogger<MatchRegistry> logger)
{
    private const int SeatsPerMatch = 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<PlayerId, MatchHost> _matches = [];

    public Guid? FindMatch(PlayerId player)
    {
        lock (_gate)
        {
            return _matches.GetValueOrDefault(player) is { IsOver: false } match ? match.Id : null;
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

    public void Start(params Participant[] participants)
    {
        ArgumentNullException.ThrowIfNull(participants);

        PlayerId[] players = [.. participants.Select(participant => participant.Player)];
        var match = Create(participants);
        Task[] previous;
        lock (_gate)
        {
            previous = [.. players.Select(_matches.GetValueOrDefault).OfType<MatchHost>().Select(ended => ended.Ended)];
            foreach (var player in players)
            {
                _matches[player] = match;
            }
        }

        _ = RunAsync(match, players, Task.WhenAll(previous));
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

    private MatchHost? Find(PlayerId player)
    {
        lock (_gate)
        {
            return _matches.GetValueOrDefault(player);
        }
    }

    private MatchHost Create(Participant[] participants)
    {
        var bots = Enumerable.Range(participants.Length, SeatsPerMatch - participants.Length).Select(_ => new PlayerId(Guid.NewGuid()));
        var game = DurakGame.Create([.. participants.Select(participant => participant.Player), .. bots], CreateRandom());
        return new MatchHost(Guid.NewGuid(), game, participants, messenger, time, options, botPace: CreateRandom());
    }

    private static SeededRandomSource CreateRandom()
    {
        return new SeededRandomSource(RandomNumberGenerator.GetBytes(SeededRandomSource.SeedLength));
    }

    private async Task RunAsync(MatchHost match, PlayerId[] players, Task previousEnded)
    {
        // A previous match may still be sending its last update.
        await previousEnded;

        Guid[] playerIds = [.. players.Select(player => player.Value)];
        LogStarted(match.Id, playerIds);
        try
        {
            await match.RunAsync();
            LogFinished(match.Id, playerIds, match.StateVersion);
        }
        catch (Exception exception)
        {
            LogFailed(exception, match.Id, playerIds, match.StateVersion);
        }

        lock (_gate)
        {
            foreach (var player in players.Where(player => _matches.GetValueOrDefault(player) == match))
            {
                _matches.Remove(player);
            }
        }
    }

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of players {PlayerIds} started")]
    private partial void LogStarted(Guid matchId, Guid[] playerIds);

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of players {PlayerIds} finished at version {StateVersion}")]
    private partial void LogFinished(Guid matchId, Guid[] playerIds, int stateVersion);

    [LoggerMessage(LogLevel.Error, "Match {MatchId} of players {PlayerIds} failed at version {StateVersion}")]
    private partial void LogFailed(Exception exception, Guid matchId, Guid[] playerIds, int stateVersion);
}
