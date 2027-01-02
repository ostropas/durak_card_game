using Durak.Client.Gameplay.ActionBar;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Connection;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Opponent;
using Durak.Client.Gameplay.Result;
using Durak.Client.Gameplay.Table;
using Durak.Client.Gameplay.TurnTimer;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Search;
using Durak.Client.UI.Widgets;
using UnityEngine;
using VContainer;

namespace Durak.Client.Gameplay
{
    public sealed class GameplayLifetimeScope : SceneLifetimeScope
    {
        [SerializeField] private OpponentView _opponent;
        [SerializeField] private DeckView _deck;
        [SerializeField] private TableView _table;
        [SerializeField] private HandView _hand;
        [SerializeField] private ActionBarView _actionBar;
        [SerializeField] private TurnTimerView _turnTimer;
        [SerializeField] private ResultView _result;
        [SerializeField] private SearchView _search;
        [SerializeField] private ConnectionOverlay _connectionOverlay;
        [SerializeField] private UiButton _menuButton;
        [SerializeField] private RectTransform _windows;
        [SerializeField] private CardPool _cards;
        [SerializeField] private LookPictures _lookPictures;
        [SerializeField] private FeltView _felt;
        [SerializeField] private TutorialView _tutorial;

        protected override void ConfigureScene(IContainerBuilder builder) =>
            builder.InstallGameplay(_opponent, _deck, _table, _hand, _actionBar, _turnTimer, _result, _search, _connectionOverlay, _menuButton, _windows, _cards, _lookPictures, _felt, _tutorial);
    }
}
