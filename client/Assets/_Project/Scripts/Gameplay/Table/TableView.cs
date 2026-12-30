using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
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
        [SerializeField] private TransferPlaceView _transferPlace;

        public void Show(IReadOnlyList<TableCard> cards, TransferOffer? transfer, MatchMotion motion)
        {
            var slots = transfer.HasValue ? cards.Count + 1 : cards.Count;
            var width = slots > MostFullSizeCards ? SmallCardWidth : CardWidth;
            var offset = DefenseOffset * width;
            var slot = new Vector2(width + offset.x, width * CardView.Aspect - offset.y);
            var columns = slots == 4 ? 2 : Mathf.Min(slots, 3);
            var rows = columns == 0 ? 0 : (slots + columns - 1) / columns;
            var places = new List<CardPlace>(cards.Count * 2);
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var center = CenterOf(i);
                places.Add(new CardPlace(card.Attack, card.Defense == null ? center : center - offset / 2f, width, isHighlighted: card.IsTarget, tiltDegrees: FixedTiltOf(card.Attack)));
                if (card.Defense != null)
                {
                    places.Add(new CardPlace(card.Defense, center + offset / 2f, width, tiltDegrees: FixedTiltOf(card.Defense)));
                }
            }

            Vector2? freePlace = null;
            if (transfer is { } offer)
            {
                var center = CenterOf(cards.Count);
                _transferPlace.Show(offer, center, width);
                freePlace = offer.IsTarget ? center : null;
            }
            else
            {
                _transferPlace.Hide();
            }

            _cards.Lay(CardArea.Table, transform, places, from: motion == MatchMotion.Appear ? null : _opponent, to: Exit(motion), freePlace);

            Vector2 CenterOf(int index)
            {
                var row = index / columns;
                var inRow = Mathf.Min(columns, slots - row * columns);
                return new Vector2(
                    (index % columns - (inRow - 1) / 2f) * (slot.x + Gap),
                    ((rows - 1) / 2f - row) * (slot.y + Gap));
            }
        }

        private static float FixedTiltOf(Card card) => ((int)card.Rank * 7 + (int)card.Suit * 3) % (MostTiltDegrees * 2 + 1) - MostTiltDegrees;

        private RectTransform Exit(MatchMotion motion) => motion switch
        {
            MatchMotion.Beaten => _discard,
            MatchMotion.Taken => _opponent,
            _ => null
        };
    }
}
