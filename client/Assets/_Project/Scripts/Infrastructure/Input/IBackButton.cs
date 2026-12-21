using R3;

namespace Durak.Client.Infrastructure.Input
{
    public interface IBackButton
    {
        Observable<Unit> Pressed { get; }
    }
}
