using System;
using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.Gameplay.Hand
{
    // Its bottom edge is the line the tops of the resting cards touch.
    [RequireComponent(typeof(RectTransform))]
    [DisallowMultipleComponent]
    public sealed class HandView : MonoBehaviour, IHandView
    {
        private const float CardWidth = 294f;
        private const float SmallCardWidth = 255f;
        private const int MostFullSizeCards = 8;
        private const float WidestStep = 0.8f;
        private const float NarrowestStep = 75f;
        private const float RowOffset = 155f;
        private const float RaisedOffset = 44f;
        private const float SelectedOffset = 110f;

        [SerializeField] private CardPool _cards;

        private IReadOnlyList<HandCard> _shown = Array.Empty<HandCard>();

        public Observable<Card> CardTapped => _cards.Tapped;

        public void Show(IReadOnlyList<HandCard> cards)
        {
            _shown = cards;
            Arrange();
        }

        // The canvas gets its final width after the first layout.
        private void OnRectTransformDimensionsChange() => Arrange();

        private void Arrange()
        {
            var width = ((RectTransform)transform).rect.width;
            var cardWidth = _shown.Count > MostFullSizeCards ? SmallCardWidth : CardWidth;
            var splits = _shown.Count > 1 && (width - cardWidth) / (_shown.Count - 1) < NarrowestStep;
            var upperRow = splits ? (_shown.Count + 1) / 2 : 0;
            ArrangeRow(0, upperRow, width, cardWidth, RowOffset);
            ArrangeRow(upperRow, _shown.Count, width, cardWidth, 0f);
            _cards.HideFrom(_shown.Count);
        }

        private void ArrangeRow(int from, int to, float width, float cardWidth, float y)
        {
            var gaps = Mathf.Max(to - from - 1, 1);
            var step = Mathf.Min(cardWidth * WidestStep, (width - cardWidth) / gaps);
            var left = -step * (to - from - 1) / 2f;
            for (var i = from; i < to; i++)
            {
                var card = _shown[i];
                var view = _cards.Get(i);
                view.Show(card.Card, card.Pose == HandCardPose.Dimmed);
                view.Place(new Vector2(left + (i - from) * step, y + Offset(card.Pose) - cardWidth * CardView.Aspect / 2f), cardWidth);
            }
        }

        private static float Offset(HandCardPose pose) => pose switch
        {
            HandCardPose.Raised => RaisedOffset,
            HandCardPose.Selected => SelectedOffset,
            _ => 0f
        };
    }
}
