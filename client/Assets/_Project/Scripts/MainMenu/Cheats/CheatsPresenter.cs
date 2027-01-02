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

        private bool _asksToConfirmReset;

        public CheatsPresenter(CheatsView view, CheatService cheats, IProfileModel profile)
        {
            _view = view;
            _cheats = cheats;
            _profile = profile;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            AskToConfirmReset(false);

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
                .Subscribe(this, static (_, presenter) => presenter.Reset())
                .AddTo(untilClosed);
            Observable.Merge(_view.CoinsClicked, _view.CrystalsClicked, _view.RatingDownClicked, _view.RatingUpClicked)
                .Subscribe(this, static (_, presenter) => presenter.AskToConfirmReset(false))
                .AddTo(untilClosed);
        }

        private void Reset()
        {
            if (_asksToConfirmReset)
            {
                _cheats.ForgetGuestAndQuit();
                return;
            }

            AskToConfirmReset(true);
        }

        private void AskToConfirmReset(bool asks)
        {
            _asksToConfirmReset = asks;
            _view.AskToConfirmReset(asks);
        }

        private void ChangeRating(int change) => _cheats.SetRating(Math.Max(0, _profile.Profile.CurrentValue.Rating + change));
    }
}
