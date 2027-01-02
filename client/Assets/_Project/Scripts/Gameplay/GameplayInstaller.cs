using Durak.Client.Gameplay.ActionBar;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Connection;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Leave;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Menu;
using Durak.Client.Gameplay.Opponent;
using Durak.Client.Gameplay.Result;
using Durak.Client.Gameplay.Search;
using Durak.Client.Gameplay.Table;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Gameplay.TurnTimer;
using Durak.Client.Infrastructure.Mvp;
using Durak.Client.Root.Looks;
using Durak.Client.UI.Looks;
using Durak.Client.UI.Search;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.Gameplay
{
    public static class GameplayInstaller
    {
        public static void InstallGameplay(
            this IContainerBuilder builder,
            OpponentView opponent,
            DeckView deck,
            TableView table,
            HandView hand,
            ActionBarView actionBar,
            TurnTimerView turnTimer,
            ResultView result,
            SearchView search,
            ConnectionOverlay connectionOverlay,
            UiButton menuButton,
            RectTransform windows,
            CardPool cards,
            LookPictures lookPictures,
            FeltView felt,
            TutorialView tutorial)
        {
            builder.RegisterEntryPoint<MatchService>();
            builder.RegisterEntryPoint<MatchPlayback>().AsSelf();
            builder.RegisterEntryPoint<CardPlay>().AsSelf();
            builder.RegisterEntryPoint<MatchSounds>();
            builder.RegisterEntryPoint<TutorialGuide>().AsSelf();
            builder.Register<MatchText>(Lifetime.Singleton);
            builder.RegisterInstance(lookPictures);

            builder.RegisterWindowService(windows);
            builder.RegisterWindow<MatchMenuView, MatchMenuView, MatchMenuPresenter>(MatchMenuPresenter.Address);
            builder.RegisterEntryPoint<MatchMenuOpener>().WithParameter(menuButton);
            builder.Register<TableExit>(Lifetime.Singleton);
            builder.RegisterWindow<ILeaveMatchView, LeaveMatchView, LeaveMatchPresenter>(LeaveMatchPresenter.Address);

            builder.RegisterViewPresenter<OpponentView, OpponentView, OpponentPresenter>(opponent);
            builder.RegisterViewPresenter<DeckView, DeckView, DeckPresenter>(deck);
            builder.RegisterViewPresenter<ITableView, TableView, TablePresenter>(table);
            builder.RegisterViewPresenter<IHandView, HandView, HandPresenter>(hand);
            builder.RegisterViewPresenter<IActionBarView, ActionBarView, ActionBarPresenter>(actionBar);
            builder.RegisterViewPresenter<ITurnTimerView, TurnTimerView, TurnTimerPresenter>(turnTimer);
            builder.RegisterViewPresenter<IResultView, ResultView, ResultPresenter>(result);
            builder.RegisterViewPresenter<ISearchView, SearchView, NextMatchSearchPresenter>(search);
            builder.RegisterViewPresenter<ConnectionOverlay, ConnectionOverlay, ConnectionOverlayPresenter>(connectionOverlay);
            builder.RegisterViewPresenter<CardPool, CardPool, CardBackPresenter>(cards);
            builder.RegisterViewPresenter<FeltView, FeltView, FeltPresenter>(felt);
            builder.RegisterViewPresenter<ITutorialView, TutorialView, TutorialPresenter>(tutorial);
        }
    }
}
