using Durak.Client.UI.Widgets;
using Durak.Contracts;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.MainMenu.Shop
{
    [DisallowMultipleComponent]
    public sealed class LookView : MonoBehaviour, ILookView
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private RawImage _felt;
        [SerializeField] private GameObject _backsInAFan;
        [SerializeField] private GameObject _cardsInPlay;
        [SerializeField] private Image[] _cardBacks;
        [SerializeField] private UiButton _action;
        [SerializeField] private TMP_Text _actionTitle;
        [SerializeField] private GameObject _actionHintRow;
        [SerializeField] private CurrencyIcon _actionCurrency;
        [SerializeField] private TMP_Text _actionHint;
        [SerializeField] private GameObject _unavailable;
        [SerializeField] private TMP_Text _reason;
        [SerializeField] private TMP_Text _reasonHint;

        public Observable<Unit> ActionClicked => _action.Clicked;

        public void ShowLook(string look, LookKind kind, Sprite cardBack)
        {
            _title.text = look;
            _backsInAFan.SetActive(kind == LookKind.CardBack);
            _cardsInPlay.SetActive(kind == LookKind.Felt);
            foreach (var back in _cardBacks)
            {
                back.sprite = cardBack;
            }
        }

        public void ShowFelt(Texture feltOrNullWhileLoading)
        {
            _felt.texture = feltOrNullWhileLoading;
            _felt.enabled = feltOrNullWhileLoading;
        }

        public void ShowAction(LookAction action)
        {
            var isAvailable = action.Kind != LookActionKind.None;
            _action.gameObject.SetActive(isAvailable);
            _unavailable.SetActive(!isAvailable);
            _actionTitle.text = action.Title;
            _actionCurrency.Show(action.PriceIn);
            _actionHint.text = action.Hint;
            _actionHintRow.SetActive(action.Hint.Length > 0);
            _reason.text = action.Title;
            _reasonHint.text = action.Hint;
            _reasonHint.gameObject.SetActive(action.Hint.Length > 0);
        }

        public void SetActionEnabled(bool enabled) => _action.SetInteractable(enabled);
    }
}
