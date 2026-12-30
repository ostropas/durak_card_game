using Durak.Client.UI.Theme;
using Durak.Client.UI.Widgets;
using Durak.Contracts;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.MainMenu.Shop
{
    [DisallowMultipleComponent]
    public sealed class LookCell : MonoBehaviour
    {
        [SerializeField] private UiButton _button;
        [SerializeField] private Image _picture;
        [SerializeField] private GameObject _inUse;
        [SerializeField] private CurrencyIcon _currency;
        [SerializeField] private TMP_Text _tag;
        [SerializeField] private ThemeGraphic _tagColor;

        private LookId _look;

        public Observable<LookId> Clicked => _button.Clicked.Select(this, static (_, cell) => cell._look);

        public void Show(LookGoods goods)
        {
            _look = goods.Look;
            _picture.sprite = goods.Picture;
            _inUse.SetActive(goods.State == LookState.InUse);
            _currency.Show(goods.PriceIn);
            _tag.text = goods.Tag;
            _tagColor.SetToken(goods.State switch
            {
                LookState.InUse => ThemeColor.Gold,
                LookState.Owned => ThemeColor.TextSecondary,
                _ => ThemeColor.TextPrimary
            });
        }
    }
}
