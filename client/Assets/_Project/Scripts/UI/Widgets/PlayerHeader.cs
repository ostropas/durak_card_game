using TMPro;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class PlayerHeader : MonoBehaviour, IPlayerHeaderView
    {
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _rating;

        public void SetName(string playerName) => _name.SetText(playerName);

        public void SetRating(int rating) => _rating.SetText(AmountFormat.Grouped(rating));
    }
}
