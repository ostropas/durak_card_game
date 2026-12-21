using R3;

namespace Durak.Client.Root.Player
{
    public interface IProfileModel
    {
        ReadOnlyReactiveProperty<PlayerProfile> Profile { get; }
    }
}
