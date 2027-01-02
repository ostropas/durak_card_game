using System;

namespace Durak.Contracts
{
    /// <summary>
    /// The body of <c>POST /v1/cheats</c>, as JSON with camelCase names: changes the player's own progress for a developer.
    /// The server answers 204 and sends <see cref="ProfileChanged"/>; a repeat with the same id also gets 204 and adds nothing.
    /// It answers 400 to a negative number, and 404 when its settings do not allow cheats, as in the cloud.
    /// </summary>
    /// <param name="Id">Names the cheat: the coins and crystals of one id are added once.</param>
    /// <param name="Coins">The coins to add.</param>
    /// <param name="Crystals">The crystals to add.</param>
    /// <param name="Rating">The new rating, or null to keep the current one.</param>
    public sealed record Cheat(
        Guid Id,
        int Coins = 0,
        int Crystals = 0,
        int? Rating = null);
}
