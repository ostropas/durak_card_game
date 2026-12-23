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

    public bool TryRejoin(PlayerId player)
    {
        lock (_gate)
        {
            return _matches.TryGetValue(player, out var match) && match.TryRejoin(player);
        }
    }

    public void Start(params PlayerId[] players)
    {
        ArgumentNullException.ThrowIfNull(players);

        var match = Create(players);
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

        MatchHost? match;
        lock (_gate)
        {
            match = _matches.GetValueOrDefault(player);
        }

        if (match is null || !match.TryPost(player, command))
        {
            var reply = new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.GameFinished);
            messenger.Send(player, new Envelope(MessageType.CommandReply, command.RequestId, ProtocolSerializer.Serialize(reply)));
        }
    }

    private MatchHost Create(PlayerId[] players)
    {
        PlayerId[] bots = [.. Enumerable.Range(players.Length, SeatsPerMatch - players.Length).Select(_ => new PlayerId(Guid.NewGuid()))];
        var random = new SeededRandomSource(RandomNumberGenerator.GetBytes(SeededRandomSource.SeedLength));
        var game = DurakGame.Create([.. players, .. bots], random);
        return new MatchHost(Guid.NewGuid(), game, bots, messenger, time, options.TurnTime);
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
