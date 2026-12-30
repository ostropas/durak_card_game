using Durak.Contracts;

namespace Durak.Matches;

public sealed record PlayerProfile(string Nickname, long Coins, int Rating, int Version, AvatarId Avatar)
{
    public PublicProfile ToPublic()
    {
        return new PublicProfile(Nickname, Avatar);
    }
}
