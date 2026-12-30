using Durak.Contracts;

namespace Durak.Matches;

public sealed record PlayerProfile(string Nickname, long Coins, int Rating, int Version, AvatarId Avatar, long Crystals, LookId CardBack, LookId Felt)
{
    public PublicProfile ToPublic()
    {
        return new PublicProfile(Nickname, Avatar);
    }
}
