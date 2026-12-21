using TMPro;
using UnityEngine;

namespace Durak.Client.UI.Widgets
{
    [DisallowMultipleComponent]
    public sealed class Badge : MonoBehaviour, IBadgeView
    {
        private const int MaxShown = 99;
        private const string Overflow = "99+";

        [SerializeField] private TMP_Text _count;

        public void SetCount(int count)
        {
            gameObject.SetActive(count > 0);
            if (count > MaxShown)
            {
                _count.SetText(Overflow);
                return;
            }

            _count.SetText("{0}", count);
        }
    }
}
