using Durak.Contracts;
using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class StubProfiles : IPlayerProfiles
{
    public PlayerProfile Profile { get; set; } = new("Player", Coins: 1000, Rating: 1000, Version: 0, AvatarId.Gentleman, Crystals: 0, LookId.EmeraldBack, LookId.GreenFelt);

    public bool IsNewcomer { get; set; }

    public Task<bool> IsNewcomerAsync(PlayerId player, CancellationToken cancellationToken)
    {
        return Task.FromResult(IsNewcomer);
    }

    public Task<PlayerProfile?> FindProfileAsync(PlayerId player, CancellationToken cancellationToken)
    {
        var (nickname, avatar) = TestProfiles.Of(player);
        return Task.FromResult<PlayerProfile?>(Profile with { Nickname = nickname, Avatar = avatar });
    }
}
