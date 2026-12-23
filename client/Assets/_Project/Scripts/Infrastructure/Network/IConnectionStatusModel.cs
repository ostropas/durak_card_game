using R3;

namespace Durak.Client.Infrastructure.Network
{
    public interface IConnectionStatusModel
    {
        ReadOnlyReactiveProperty<ConnectionStatus> Status { get; }
    }
}
