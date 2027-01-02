using Durak.Domain;

namespace Durak.Matches;

public interface IPlayerProfiles
{
    Task<PlayerProfile?> FindProfileAsync(PlayerId player, CancellationToken cancellationToken);

    Task<bool> IsNewcomerAsync(PlayerId player, CancellationToken cancellationToken);
}
