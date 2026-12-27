using Durak.Client.Gameplay.Match;
using Durak.Client.Root.Navigation;
using Durak.Client.UI.Windows;
using R3;

namespace Durak.Client.Gameplay.Leave
{
    public sealed class LeaveMatchPresenter : IWindowPresenter
    {
        public const string Address = "Window_LeaveMatch";

        private readonly ILeaveMatchView _view;
        private readonly IMatchModel _model;
        private readonly IMatchService _match;
        private readonly ISceneNavigation _navigation;
        private readonly IWindowService _windows;

        public LeaveMatchPresenter(
            ILeaveMatchView view,
            IMatchModel model,
            IMatchService match,
            ISceneNavigation navigation,
            IWindowService windows)
        {
            _view = view;
            _model = model;
            _match = match;
            _navigation = navigation;
            _windows = windows;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _view.LeaveClicked
                .Subscribe(this, static (_, presenter) => presenter.Leave())
                .AddTo(untilClosed);

            _view.StayClicked
                .Subscribe(_windows, static (_, windows) => windows.Close<LeaveMatchPresenter>())
                .AddTo(untilClosed);

            _model.State
                .Where(static state => state is not { IsFinished: false })
                .Subscribe(_windows, static (_, windows) => windows.Close<LeaveMatchPresenter>())
                .AddTo(untilClosed);
        }

        private void Leave()
        {
            _match.Concede();
            _navigation.OpenMainMenu();
        }
    }
}
