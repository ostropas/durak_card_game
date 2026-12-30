using MessagePack;

namespace Durak.Contracts
{
    /// <summary>The player's profile as it stands now. Sent after every <see cref="Welcome"/> and after every change.</summary>
    /// <param name="Nickname">The name the player goes by.</param>
    /// <param name="Coins">The coins in the player's wallet.</param>
    /// <param name="Rating">The player's rating.</param>
    /// <param name="Version">Grows with every change. A message with a lower version than the last one is out of date.</param>
    /// <param name="Avatar">The picture the player goes by.</param>
    /// <param name="Crystals">The crystals in the player's wallet.</param>
    /// <param name="CardBack">The card back in use.</param>
    /// <param name="Felt">The table felt in use.</param>
    [MessagePackObject]
    public sealed record ProfileChanged(
        [property: Key(0)] string Nickname,
        [property: Key(1)] long Coins,
        [property: Key(2)] int Rating,
        [property: Key(3)] int Version = 0,
        [property: Key(4)] AvatarId Avatar = AvatarId.Gentleman,
        [property: Key(5)] long Crystals = 0,
        [property: Key(6)] LookId CardBack = LookId.EmeraldBack,
        [property: Key(7)] LookId Felt = LookId.GreenFelt);
}
