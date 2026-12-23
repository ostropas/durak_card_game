using System.Security.Cryptography;
using Durak.Contracts;
using Durak.Domain;
using Microsoft.Extensions.Logging;

namespace Durak.Matches;

public sealed partial class MatchRegistry(IPlayerMessenger messenger, ILogger<MatchRegistry> logger)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<PlayerId, MatchHost> _matches = [];

    public Guid? FindMatch(PlayerId player)
    {
        lock (_gate)
        {
            return _matches.GetValueOrDefault(player) is { IsOver: false } match ? match.Id : null;
        }
    }

    public void JoinQuickMatch(PlayerId player)
    {
        MatchHost match;
        MatchHost? previous;
        lock (_gate)
        {
            previous = _matches.GetValueOrDefault(player);
            if (previous is not null && previous.TryRejoin(player))
            {
                return;
            }

            match = CreateAgainstBot(player);
            _matches[player] = match;
        }

        _ = RunAsync(match, player, previous?.Ended ?? Task.CompletedTask);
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

    private MatchHost CreateAgainstBot(PlayerId player)
    {
        var bot = new PlayerId(Guid.NewGuid());
        var random = new SeededRandomSource(RandomNumberGenerator.GetBytes(SeededRandomSource.SeedLength));
        return new MatchHost(Guid.NewGuid(), DurakGame.Create([player, bot], random), [bot], messenger);
    }

    private async Task RunAsync(MatchHost match, PlayerId player, Task previousEnded)
    {
        // The previous match may still be sending its last update.
        await previousEnded;

        LogStarted(match.Id, player.Value);
        try
        {
            await match.RunAsync();
            LogFinished(match.Id, player.Value, match.StateVersion);
        }
        catch (Exception exception)
        {
            LogFailed(exception, match.Id, player.Value, match.StateVersion);
        }

        lock (_gate)
        {
            if (_matches.GetValueOrDefault(player) == match)
            {
                _matches.Remove(player);
            }
        }
    }

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of player {PlayerId} started")]
    private partial void LogStarted(Guid matchId, Guid playerId);

    [LoggerMessage(LogLevel.Information, "Match {MatchId} of player {PlayerId} finished at version {StateVersion}")]
    private partial void LogFinished(Guid matchId, Guid playerId, int stateVersion);

    [LoggerMessage(LogLevel.Error, "Match {MatchId} of player {PlayerId} failed at version {StateVersion}")]
    private partial void LogFailed(Exception exception, Guid matchId, Guid playerId, int stateVersion);
}
