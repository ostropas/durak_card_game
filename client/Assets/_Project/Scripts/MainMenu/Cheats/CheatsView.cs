using Durak.Client.Root.Player;
using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Cheats
{
    [DisallowMultipleComponent]
    public sealed class CheatsView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _state;
        [SerializeField] private CanvasGroup _buttons;
        [SerializeField] private UiButton _coins;
        [SerializeField] private UiButton _crystals;
        [SerializeField] private UiButton _ratingDown;
        [SerializeField] private UiButton _ratingUp;
        [SerializeField] private UiButton _reset;
        [SerializeField] private TMP_Text _resetLabel;

        public Observable<Unit> CoinsClicked => _coins.Clicked;
        public Observable<Unit> CrystalsClicked => _crystals.Clicked;
        public Observable<Unit> RatingDownClicked => _ratingDown.Clicked;
        public Observable<Unit> RatingUpClicked => _ratingUp.Clicked;
        public Observable<Unit> ResetClicked => _reset.Clicked;

        public void Show(CheatState state)
        {
            _state.text = state.ToText();
            _buttons.interactable = state != CheatState.Sending;
        }

        public void AskToConfirmReset(bool asks) => _resetLabel.text = asks ? "Tap again to reset" : "Reset and quit";
    }
}
