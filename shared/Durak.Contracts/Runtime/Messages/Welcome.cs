using System;
using MessagePack;

namespace Durak.Contracts
{
    /// <summary>Accepts a <see cref="Hello"/>: from now on the connection belongs to the player.</summary>
    /// <param name="PlayerId">The player's id, the same on every connection.</param>
    /// <param name="ActiveMatchId">The match the player is still in, which <see cref="QueueJoin"/> returns them to; null without one.</param>
    /// <param name="IsNewcomer">Whether the player has not finished a match yet, so that <see cref="QueueJoin.WantsTutorial"/> gives them a tutorial.</param>
    /// <param name="IsTutorialActive">Whether <paramref name="ActiveMatchId"/> is a tutorial: it waits only for a player whose table is still open, and any <see cref="QueueJoin.TableId"/> ends it.</param>
    [MessagePackObject]
    public sealed record Welcome(
        [property: Key(0)] Guid PlayerId,
        [property: Key(1)] Guid? ActiveMatchId = null,
        [property: Key(2)] bool IsNewcomer = false,
        [property: Key(3)] bool IsTutorialActive = false);
}
