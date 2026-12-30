using Durak.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class AvatarView : MonoBehaviour
    {
        [SerializeField] private AvatarPictures _pictures;
        [SerializeField] private Image _portrait;

        public void Show(AvatarId? avatarOrNullForBot) => _portrait.sprite = _pictures.Get(avatarOrNullForBot);
    }
}
