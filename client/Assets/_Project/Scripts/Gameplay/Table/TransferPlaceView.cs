using Durak.Client.Gameplay.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.Gameplay.Table
{
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class TransferPlaceView : MonoBehaviour
    {
        [SerializeField] private GameObject _quietFrame;
        [SerializeField] private GameObject _targetFrame;
        [SerializeField] private Image _rank;
        [SerializeField] private CardFaces _faces;

        public void Show(TransferOffer offer, Vector2 position, float width)
        {
            var place = (RectTransform)transform;
            place.anchoredPosition = position;
            place.sizeDelta = new Vector2(width, width * CardView.Aspect);
            _rank.sprite = _faces.GetRank(offer.Rank);
            _quietFrame.SetActive(!offer.IsTarget);
            _targetFrame.SetActive(offer.IsTarget);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
