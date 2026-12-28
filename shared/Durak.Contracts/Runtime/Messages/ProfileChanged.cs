using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player's profile as it stands now. Sent after every <see cref="Welcome"/>.</summary>
    /// <param name="Nickname">The name the player goes by.</param>
    /// <param name="Coins">The coins in the player's wallet.</param>
    /// <param name="Rating">The player's rating.</param>
    [MessagePackObject]
    public sealed record ProfileChanged(
        [property: Key(0)] string Nickname,
        [property: Key(1)] long Coins,
        [property: Key(2)] int Rating);
}
