using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Play
{
    [DisallowMultipleComponent]
    public sealed class PlaySlot : MonoBehaviour
    {
        [SerializeField] private UiButton _play;
        [SerializeField] private TMP_Text _entry;
        [SerializeField] private GameObject _unavailable;
        [SerializeField] private TMP_Text _reason;
        [SerializeField] private TMP_Text _detail;

        public Observable<Unit> PlayClicked => _play.Clicked;

        public void Show(PlayOffer offer)
        {
            _entry.text = offer.Entry;
            _reason.text = offer.Reason;
            _detail.text = offer.Detail;
            _detail.gameObject.SetActive(offer.Detail.Length > 0);
            _play.gameObject.SetActive(offer.IsAvailable);
            _unavailable.SetActive(!offer.IsAvailable);
        }
    }
}
