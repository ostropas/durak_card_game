using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.MainMenu.Play;
using Durak.Client.MainMenu.Search;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.Root.Tutorial;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using R3;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Home
{
    public sealed class HomePresenter : IInitializable
    {
        private readonly IHomeView _view;
        private readonly TableCatalog _catalog;
        private readonly TableAccess _access;
        private readonly OpponentSearch _search;
        private readonly TutorialModel _tutorial;
        private readonly IProfileModel _profile;
        private readonly LookPictures _pictures;
        private readonly IScopeLifetime _lifetime;

        private IReadOnlyList<CatalogTable> _tables;
        private int _shown;

        public HomePresenter(
            IHomeView view,
            TableCatalog catalog,
            TableAccess access,
            OpponentSearch search,
            TutorialModel tutorial,
            IProfileModel profile,
            LookPictures pictures,
            IScopeLifetime lifetime)
        {
            _view = view;
            _catalog = catalog;
            _access = access;
            _search = search;
            _tutorial = tutorial;
            _profile = profile;
            _pictures = pictures;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _access.Changed
                .CombineLatest(_tutorial.IsOffered, static (_, _) => Unit.Default)
                .Subscribe(this, static (_, presenter) => presenter.Show(presenter._catalog.Tables.CurrentValue))
                .AddTo(_lifetime);

            _view.TableRequested
                .Subscribe(this, static (index, presenter) => presenter.TurnTo(index))
                .AddTo(_lifetime);

            _view.PlayClicked
                .Subscribe(this, static (_, presenter) => presenter.Play())
                .AddTo(_lifetime);

            _search.State
                .Where(static search => search.Stage is SearchStage.TableClosed or SearchStage.RatingTooLow)
                .Subscribe(_catalog, static (_, catalog) => catalog.Reload())
                .AddTo(_lifetime);

            _catalog.Reload();
        }

        private void Show(IReadOnlyList<CatalogTable> tables)
        {
            if (tables != _tables)
            {
                LayOut(tables);
            }
            else if (TutorialTableOrNull() is { } tutorialTable && tutorialTable != _shown)
            {
                TurnTo(tutorialTable);
            }

            var cardBack = _pictures.Get(_profile.Profile.CurrentValue.CardBack).Picture;
            for (var i = 0; i < tables.Count; i++)
            {
                _view.ShowTable(i, tables[i].Prize, _access.IsLocked(tables[i]), cardBack);
            }

            ShowPlay();
        }

        private void LayOut(IReadOnlyList<CatalogTable> tables)
        {
            var shownBefore = _tables?.ElementAtOrDefault(_shown)?.Id;
            _tables = tables;
            _view.SetTableCount(tables.Count);
            if (tables.Count == 0)
            {
                return;
            }

            _shown = TutorialTableOrNull() ?? IndexOf(shownBefore) ?? DearestWithinReach();
            _view.OpenAt(_shown);
        }

        private int? TutorialTableOrNull() => _tutorial.IsOffered.CurrentValue ? IndexOf(_access.FreeTableOrNull()?.Id) : null;

        private int? IndexOf(int? tableId)
        {
            for (var i = 0; i < _tables.Count; i++)
            {
                if (_tables[i].Id == tableId)
                {
                    return i;
                }
            }

            return null;
        }

        private int DearestWithinReach()
        {
            var index = _tables.Count - 1;
            while (index > 0 && !_access.IsWithinReach(_tables[index]))
            {
                index--;
            }

            return index;
        }

        private void TurnTo(int index)
        {
            _shown = index;
            _view.TurnTo(index);
            ShowPlay();
        }

        private void Play()
        {
            var table = _tables[_shown].Id;
            if (_shown == TutorialTableOrNull())
            {
                _search.StartTutorial(table);
                return;
            }

            _search.Start(table);
        }

        private void ShowPlay()
        {
            var reason = _access.ReasonAgainstEveryTableOrNull();
            _view.ShowOffer(reason == null ? _access.OfferAt(_tables[_shown]) : PlayOffer.Unavailable(reason));
        }
    }
}
