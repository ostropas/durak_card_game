using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.Gameplay.Table
{
    [DisallowMultipleComponent]
    public sealed class TableView : MonoBehaviour, ITableView
    {
        private const float CardWidth = 244f;
        private const float SmallCardWidth = 216f;
        private const int MostFullSizeCards = 4;
        private const float Gap = 33f;
        private const int MostTiltDegrees = 3;

        // Where a defending card lies on the card it beats, in card widths.
        private static readonly Vector2 DefenseOffset = new(0.24f, -0.3f);

        [SerializeField] private CardPool _cards;
        [SerializeField] private RectTransform _opponent;
        [SerializeField] private RectTransform _discard;

        public Observable<Card> CardTapped => _cards.TappedIn(CardArea.Table);

        public void Show(IReadOnlyList<TableCard> cards, MatchMotion motion)
        {
            var width = cards.Count > MostFullSizeCards ? SmallCardWidth : CardWidth;
            var offset = DefenseOffset * width;
            var slot = new Vector2(width + offset.x, width * CardView.Aspect - offset.y);
            var columns = cards.Count == 4 ? 2 : Mathf.Min(cards.Count, 3);
            var rows = columns == 0 ? 0 : (cards.Count + columns - 1) / columns;
            var places = new List<CardPlace>(cards.Count * 2);
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var row = i / columns;
                var inRow = Mathf.Min(columns, cards.Count - row * columns);
                var center = new Vector2(
                    (i % columns - (inRow - 1) / 2f) * (slot.x + Gap),
                    ((rows - 1) / 2f - row) * (slot.y + Gap));
                places.Add(new CardPlace(card.Attack, card.Defense == null ? center : center - offset / 2f, width, isHighlighted: card.IsTarget, tiltDegrees: TiltOf(card.Attack)));
                if (card.Defense != null)
                {
                    places.Add(new CardPlace(card.Defense, center + offset / 2f, width, tiltDegrees: TiltOf(card.Defense)));
                }
            }

            _cards.Lay(CardArea.Table, transform, places, from: motion == MatchMotion.Appear ? null : _opponent, to: Exit(motion));
        }

        // A card lies the way it was thrown, and the same card lies the same way every time the table is laid.
        private static float TiltOf(Card card) => ((int)card.Rank * 7 + (int)card.Suit * 3) % (MostTiltDegrees * 2 + 1) - MostTiltDegrees;

        private RectTransform Exit(MatchMotion motion) => motion switch
        {
            MatchMotion.Beaten => _discard,
            MatchMotion.Taken => _opponent,
            _ => null
        };
    }
}
