using Durak.Client.UI.Widgets;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Profile
{
    [DisallowMultipleComponent]
    public sealed class AvatarOption : MonoBehaviour
    {
        [SerializeField] private UiButton _button;
        [SerializeField] private AvatarView _avatar;
        [SerializeField] private GameObject _selection;

        public Observable<Unit> Clicked => _button.Clicked;

        public void Show(AvatarId avatar) => _avatar.Show(avatar);

        public void SetSelected(bool selected) => _selection.SetActive(selected);
    }
}
