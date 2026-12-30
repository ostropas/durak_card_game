using Durak.Client.MainMenu.Play;
using Durak.Client.UI.Widgets;
using R3;
using TMPro;
using UnityEngine;

namespace Durak.Client.MainMenu.Events
{
    [DisallowMultipleComponent]
    public sealed class EventBlock : MonoBehaviour
    {
        [SerializeField] private RectTransform _pictureSlot;
        [SerializeField] private TMP_Text _timeLeft;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _hint;
        [SerializeField] private TMP_Text _prize;
        [SerializeField] private PlaySlot _play;

        private GameObject _shownPrefab;
        private GameObject _picture;

        public Observable<Unit> PlayClicked => _play.PlayClicked;

        public void Show(GameObject picture, string title, string hint, long prize)
        {
            SetPicture(picture);
            _title.text = title;
            _hint.text = hint;
            _prize.text = AmountFormat.Grouped(prize);
        }

        public void ShowOffer(PlayOffer offer) => _play.Show(offer);

        public void ShowTimeLeft(string timeLeft) => _timeLeft.text = timeLeft;

        private void SetPicture(GameObject prefab)
        {
            if (_shownPrefab == prefab)
            {
                return;
            }

            if (_picture)
            {
                Destroy(_picture);
            }

            _shownPrefab = prefab;
            _picture = Instantiate(prefab, _pictureSlot);
        }
    }
}
