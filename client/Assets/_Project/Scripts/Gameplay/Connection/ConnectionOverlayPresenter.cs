using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using R3;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Connection
{
    public sealed class ConnectionOverlayPresenter : IInitializable
    {
        private readonly ConnectionOverlay _view;
        private readonly IConnectionStatusModel _connection;
        private readonly IScopeLifetime _lifetime;

        public ConnectionOverlayPresenter(ConnectionOverlay view, IConnectionStatusModel connection, IScopeLifetime lifetime)
        {
            _view = view;
            _connection = connection;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _connection.Status
                .Subscribe(_view, static (status, view) => view.SetShown(status != ConnectionStatus.Connected))
                .AddTo(_lifetime);
    }
}
