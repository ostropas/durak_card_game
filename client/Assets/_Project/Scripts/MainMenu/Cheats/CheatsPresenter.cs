using System;
using Durak.Client.Root.Player;
using Durak.Client.UI.Windows;
using R3;

namespace Durak.Client.MainMenu.Cheats
{
    public sealed class CheatsPresenter : IWindowPresenter
    {
        public const string Address = "Window_Cheats";

        private const int Coins = 10_000;
        private const int Crystals = 1_000;
        private const int RatingStep = 100;

        private readonly CheatsView _view;
        private readonly CheatService _cheats;
        private readonly IProfileModel _profile;

        public CheatsPresenter(CheatsView view, CheatService cheats, IProfileModel profile)
        {
            _view = view;
            _cheats = cheats;
            _profile = profile;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            _cheats.State
                .Subscribe(_view, static (state, view) => view.Show(state))
                .AddTo(untilClosed);

            _view.CoinsClicked
                .Subscribe(_cheats, static (_, cheats) => cheats.AddCoins(Coins))
                .AddTo(untilClosed);
            _view.CrystalsClicked
                .Subscribe(_cheats, static (_, cheats) => cheats.AddCrystals(Crystals))
                .AddTo(untilClosed);
            _view.RatingDownClicked
                .Subscribe(this, static (_, presenter) => presenter.ChangeRating(-RatingStep))
                .AddTo(untilClosed);
            _view.RatingUpClicked
                .Subscribe(this, static (_, presenter) => presenter.ChangeRating(RatingStep))
                .AddTo(untilClosed);
            _view.ResetClicked
                .Subscribe(_cheats, static (_, cheats) => cheats.ResetProgressAndQuit())
                .AddTo(untilClosed);
        }

        private void ChangeRating(int change) => _cheats.SetRating(Math.Max(0, _profile.Profile.CurrentValue.Rating + change));
    }
}
