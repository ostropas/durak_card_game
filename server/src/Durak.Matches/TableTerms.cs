using Durak.Contracts;

namespace Durak.Matches;

public sealed record TableTerms(MatchTable Table, long Entry, int? MinRating)
{
    public QueueRefusalReason? RefusalFor(PlayerProfile player)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (player.Rating < MinRating)
        {
            return QueueRefusalReason.RatingTooLow;
        }

        return player.Coins < Entry ? QueueRefusalReason.NotEnoughCoins : null;
    }
}
