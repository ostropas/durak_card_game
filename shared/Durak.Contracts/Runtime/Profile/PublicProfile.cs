using MessagePack;

namespace Durak.Contracts
{
    /// <summary>
    /// What other players see of a player. The player chooses it: it is also the body of <c>PUT /v1/profile</c>, as JSON with camelCase names.
    /// The server answers 204 and sends <see cref="ProfileChanged"/>, or 400 when the choice breaks <see cref="NicknameRules"/> or names no <see cref="AvatarId"/>.
    /// </summary>
    /// <param name="Nickname">The name the player goes by.</param>
    /// <param name="Avatar">The picture the player goes by.</param>
    [MessagePackObject]
    public sealed record PublicProfile(
        [property: Key(0)] string Nickname,
        [property: Key(1)] AvatarId Avatar);
}
