using Durak.Contracts;
using Durak.Matches;

namespace Durak.Persistence;

public sealed class Player
{
    public required Guid Id { get; init; }

    public required string FirebaseUid { get; init; }

    public required string Nickname { get; set; }

    public AvatarId Avatar { get; set; }

    public required DateTimeOffset CreatedAt { get; init; }

    public int Version { get; set; }

    public required Wallet Wallet { get; init; }

    public required PlayerStats Stats { get; init; }

    public PlayerProfile ToProfile()
    {
        return new PlayerProfile(Nickname, Wallet.Coins, Stats.Rating, Version, Avatar);
    }
}
