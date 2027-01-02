using Durak.Client.Core.Lifetime;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Tutorial;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Tutorial
{
    public sealed class TutorialInvitePresenter : IInitializable
    {
        private readonly ITutorialInviteView _view;
        private readonly TutorialModel _tutorial;
        private readonly TableAccess _access;
        private readonly OpponentSearch _search;
        private readonly MainMenuNavigation _navigation;
        private readonly IScopeLifetime _lifetime;

        public TutorialInvitePresenter(
            ITutorialInviteView view,
            TutorialModel tutorial,
            TableAccess access,
            OpponentSearch search,
            MainMenuNavigation navigation,
            IScopeLifetime lifetime)
        {
            _view = view;
            _tutorial = tutorial;
            _access = access;
            _search = search;
            _navigation = navigation;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _tutorial.IsOffered
                .CombineLatest(
                    _access.Changed.Select(_access, static (_, access) => CanPlayForFree(access)),
                    _search.State,
                    _navigation.CurrentTab,
                    static (isOffered, canPlay, search, tab) =>
                        isOffered && canPlay && search.Stage == SearchStage.Idle && tab == MainMenuTab.Home)
                .DistinctUntilChanged()
                .Subscribe(_view, static (isInvited, view) => Show(isInvited, view))
                .AddTo(_lifetime);

            _view.SkipClicked
                .Subscribe(_tutorial, static (_, tutorial) => tutorial.SkipUntilNextLaunch())
                .AddTo(_lifetime);
        }

        private static bool CanPlayForFree(TableAccess access) => access.FreeTableOrNull() is { } table && access.OfferAt(table).IsAvailable;

        private static void Show(bool isInvited, ITutorialInviteView view)
        {
            if (isInvited)
            {
                view.Show();
                return;
            }

            view.Hide();
        }
    }
}
