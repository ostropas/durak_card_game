using Durak.Domain;

namespace Durak.Matches.Tests.Support;

internal sealed class StubProfiles : IPlayerProfiles
{
    public PlayerProfile Profile { get; set; } = new("Player", Coins: 1000, Rating: 1000, Version: 0);

    public Task<PlayerProfile?> FindProfileAsync(PlayerId player, CancellationToken cancellationToken)
    {
        return Task.FromResult<PlayerProfile?>(Profile);
    }
}
