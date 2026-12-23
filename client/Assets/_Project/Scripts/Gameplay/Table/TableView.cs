using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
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

        // Where a defending card lies on the card it beats, in card widths.
        private static readonly Vector2 DefenseOffset = new(0.24f, -0.3f);

        [SerializeField] private CardPool _cards;

        public Observable<Card> CardTapped => _cards.Tapped;

        public void Show(IReadOnlyList<TableCard> cards)
        {
            var width = cards.Count > MostFullSizeCards ? SmallCardWidth : CardWidth;
            var offset = DefenseOffset * width;
            var slot = new Vector2(width + offset.x, width * CardView.Aspect - offset.y);
            var columns = cards.Count == 4 ? 2 : Mathf.Min(cards.Count, 3);
            var rows = columns == 0 ? 0 : (cards.Count + columns - 1) / columns;
            var used = 0;
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var row = i / columns;
                var inRow = Mathf.Min(columns, cards.Count - row * columns);
                var center = new Vector2(
                    (i % columns - (inRow - 1) / 2f) * (slot.x + Gap),
                    ((rows - 1) / 2f - row) * (slot.y + Gap));
                var attack = _cards.Get(used++);
                attack.Show(card.Attack, dimmed: false);
                attack.SetHighlighted(card.IsTarget);
                attack.Place(card.Defense == null ? center : center - offset / 2f, width);
                if (card.Defense != null)
                {
                    var defense = _cards.Get(used++);
                    defense.Show(card.Defense, dimmed: false);
                    defense.Place(center + offset / 2f, width);
                }
            }

            _cards.HideFrom(used);
        }
    }
}
