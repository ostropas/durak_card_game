using Durak.Contracts;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class PlayerHeader : MonoBehaviour, IPlayerHeaderView
    {
        [SerializeField] private UiButton _button;
        [SerializeField] private AvatarView _avatar;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _rating;

        public Observable<Unit> Clicked => _button.Clicked;

        public void SetAvatar(AvatarId avatar) => _avatar.Show(avatar);

        public void SetName(string playerName) => _name.SetText(playerName);

        public void SetRating(int rating) => _rating.SetText(AmountFormat.Grouped(rating));
    }
}
