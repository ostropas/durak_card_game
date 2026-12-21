using Durak.Client.UI.Theme;
using R3;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class TabButton : MonoBehaviour
    {
        [SerializeField] private UiButton _button;
        [SerializeField] private GameObject _selectedBackground;
        [SerializeField] private ThemeGraphic _icon;
        [SerializeField] private ThemeGraphic _label;
        [SerializeField] private Badge _badge;

        public Observable<Unit> Clicked => _button.Clicked;

        public void SetSelected(bool selected)
        {
            var token = selected ? ThemeColor.Gold : ThemeColor.Muted;
            _selectedBackground.SetActive(selected);
            _icon.SetToken(token);
            _label.SetToken(token);
        }

        public void SetBadge(int count) => _badge.SetCount(count);
    }
}
