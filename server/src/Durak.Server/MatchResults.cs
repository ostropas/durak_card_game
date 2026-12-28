using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;

namespace Durak.Server;

internal sealed partial class MatchResults(MatchStore store, IPlayerMessenger messenger, TimeProvider time, ILogger<MatchResults> logger) : IMatchResults
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];

    public async Task RecordAsync(MatchResult result, byte[] seed)
    {
        foreach (var reward in await StoreAsync(result, seed))
        {
            var ended = new MatchEnded(result.MatchId, reward.RatingDelta, reward.Prize);
            messenger.Send(reward.Player, new Envelope(MessageType.MatchEnded, 0, ProtocolSerializer.Serialize(ended)));
            messenger.Send(reward.Player, reward.Profile.ToEnvelope());
        }
    }

    private async Task<IReadOnlyList<MatchReward>> StoreAsync(MatchResult result, byte[] seed)
    {
        foreach (var delay in RetryDelays)
        {
            try
            {
                return await store.RecordAsync(result, seed);
            }
            catch (Exception exception)
            {
                LogRetry(exception, result.MatchId, delay);
                await Task.Delay(delay, time);
            }
        }

        try
        {
            return await store.RecordAsync(result, seed);
        }
        catch (Exception exception)
        {
            LogLost(exception, result.MatchId);
            return [];
        }
    }

    [LoggerMessage(LogLevel.Warning, "The result of match {MatchId} is not stored yet, trying again in {Delay}")]
    private partial void LogRetry(Exception exception, Guid matchId, TimeSpan delay);

    [LoggerMessage(LogLevel.Error, "The result of match {MatchId} is lost")]
    private partial void LogLost(Exception exception, Guid matchId);
}
