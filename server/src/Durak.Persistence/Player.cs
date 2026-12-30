using Durak.Contracts;
using Durak.Matches;

namespace Durak.Persistence;

public sealed class Player
{
    public required Guid Id { get; init; }

    public required string FirebaseUid { get; init; }

    public required string Nickname { get; set; }

    public AvatarId Avatar { get; set; }

    public LookId CardBack { get; set; } = LookId.EmeraldBack;

    public LookId Felt { get; set; } = LookId.GreenFelt;

    public required DateTimeOffset CreatedAt { get; init; }

    public int Version { get; set; }

    public required Wallet Wallet { get; init; }

    public required PlayerStats Stats { get; init; }

    public void Use(LookId look)
    {
        switch (LookRules.KindOf(look))
        {
            case LookKind.CardBack:
                CardBack = look;
                break;

            case LookKind.Felt:
                Felt = look;
                break;
        }
    }

    public PlayerProfile ToProfile()
    {
        return new PlayerProfile(Nickname, Wallet.Coins, Stats.Rating, Version, Avatar, Wallet.Crystals, CardBack, Felt);
    }
}
