using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Navigation;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using R3;

namespace Durak.Client.MainMenu.Return
{
    public sealed class ReturnToMatchPresenter : IWindowPresenter
    {
        public const string Address = "Window_ReturnToMatch";

        private readonly IReturnToMatchView _view;
        private readonly InterruptedMatch _match;
        private readonly IRealtimeClient _client;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly IWindowService _windows;

        public ReturnToMatchPresenter(
            IReturnToMatchView view,
            InterruptedMatch match,
            IRealtimeClient client,
            IConnectionStatusModel connection,
            ISceneNavigation navigation,
            IWindowService windows)
        {
            _view = view;
            _match = match;
            _client = client;
            _connection = connection;
            _navigation = navigation;
            _windows = windows;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _view.ReturnClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenGameplay())
                .AddTo(untilClosed);

            _view.LeaveClicked
                .Subscribe(this, static (_, presenter) => presenter.Leave())
                .AddTo(untilClosed);

            _connection.Status
                .Select(static status => status == ConnectionStatus.Connected)
                .Subscribe(_view, static (connected, view) => view.SetLeaveEnabled(connected))
                .AddTo(untilClosed);

            _match.Id
                .Where(static id => id == null)
                .Subscribe(_windows, static (_, windows) => windows.Close<ReturnToMatchPresenter>())
                .AddTo(untilClosed);
        }

        private void Leave()
        {
            if (_match.Id.CurrentValue is { } matchId)
            {
                _client.SendIfConnected(MessageType.Concede, new Concede(matchId));
            }
        }
    }
}
