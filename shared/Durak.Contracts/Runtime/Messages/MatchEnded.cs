using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>What a finished match changed for the player who receives this. Follows the last <see cref="MatchUpdate"/> once the result is stored.</summary>
    /// <param name="MatchId">The match that ended. The player may be in another one by now.</param>
    /// <param name="RatingDelta">The change of the player's rating.</param>
    /// <param name="Prize">The coins the player won.</param>
    [MessagePackObject]
    public sealed record MatchEnded(
        [property: Key(0)] Guid MatchId,
        [property: Key(1)] int RatingDelta,
        [property: Key(2)] long Prize);
}
