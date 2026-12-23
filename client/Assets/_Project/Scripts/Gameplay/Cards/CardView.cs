using System;
using Durak.Client.UI.Theme;
using Durak.Contracts;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Durak.Client.Gameplay.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardView : MonoBehaviour, IPointerClickHandler
    {
        public const float Aspect = 1.4f;

        [SerializeField] private ThemeGraphic _face;
        [SerializeField] private TMP_Text _rank;
        [SerializeField] private Image[] _suits;
        [SerializeField] private ThemeGraphic[] _ink;
        [SerializeField] private GameObject _highlight;
        [SerializeField] private SuitSprites _suitSprites;

        private readonly Subject<Card> _tapped = new();
        private Card _card;

        public Observable<Card> Tapped => _tapped;

        public void Show(Card card, bool dimmed)
        {
            _card = card;
            _rank.text = Label(card.Rank);
            foreach (var suit in _suits)
            {
                suit.sprite = _suitSprites.Get(card.Suit);
            }

            foreach (var ink in _ink)
            {
                ink.SetToken(SuitSprites.Color(card.Suit));
            }

            _face.SetToken(dimmed ? ThemeColor.CardFaceDimmed : ThemeColor.CardFace);
            SetHighlighted(false);
        }

        public void SetHighlighted(bool highlighted) => _highlight.SetActive(highlighted);

        public void Place(Vector2 position, float width)
        {
            var rect = (RectTransform)transform;
            rect.anchoredPosition = position;
            rect.localScale = Vector3.one * (width / rect.rect.width);
        }

        public void OnPointerClick(PointerEventData eventData) => _tapped.OnNext(_card);

        private void OnDestroy() => _tapped.Dispose();

        private static string Label(Rank rank) => rank switch
        {
            Rank.Six => "6",
            Rank.Seven => "7",
            Rank.Eight => "8",
            Rank.Nine => "9",
            Rank.Ten => "10",
            Rank.Jack => "J",
            Rank.Queen => "Q",
            Rank.King => "K",
            Rank.Ace => "A",
            _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, null)
        };
    }
}
