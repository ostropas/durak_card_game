using System;
using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Match;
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
        [SerializeField] private RectTransform _deck;

        private IReadOnlyList<HandCard> _shown = Array.Empty<HandCard>();
        private MatchMotion _motion;

        public Observable<Card> CardTapped => _cards.Tapped;
        public Observable<Card> CardPickedUp => _cards.PickedUp;
        public Observable<Card> CardPutBack => _cards.PutBack;
        public Observable<CardDrop> CardDropped => _cards.Dropped;

        public void Show(IReadOnlyList<HandCard> cards, MatchMotion motion)
        {
            _shown = cards;
            _motion = motion;
            Arrange();
        }

        public void TakeFromFingers() => _cards.TakeFromFingers();

        // The canvas gets its final width after the first layout.
        private void OnRectTransformDimensionsChange() => Arrange();

        private void Arrange()
        {
            var width = ((RectTransform)transform).rect.width;
            var cardWidth = _shown.Count > MostFullSizeCards ? SmallCardWidth : CardWidth;
            var splits = _shown.Count > 1 && (width - cardWidth) / (_shown.Count - 1) < NarrowestStep;
            var upperRow = splits ? (_shown.Count + 1) / 2 : 0;
            var places = new List<CardPlace>(_shown.Count);
            ArrangeRow(places, 0, upperRow, width, cardWidth, RowOffset);
            ArrangeRow(places, upperRow, _shown.Count, width, cardWidth, 0f);
            _cards.Lay(CardArea.Hand, transform, places, from: _motion == MatchMotion.Appear ? null : _deck, to: null);
        }

        private void ArrangeRow(List<CardPlace> places, int from, int to, float width, float cardWidth, float y)
        {
            var gaps = Mathf.Max(to - from - 1, 1);
            var step = Mathf.Min(cardWidth * WidestStep, (width - cardWidth) / gaps);
            var left = -step * (to - from - 1) / 2f;
            for (var i = from; i < to; i++)
            {
                var card = _shown[i];
                var position = new Vector2(left + (i - from) * step, y + Offset(card.Pose) - cardWidth * CardView.Aspect / 2f);
                var entersAfter = _motion == MatchMotion.Deal ? (float)MatchFrames.DealTurnOfOwnCard(i).TotalSeconds : 0f;
                places.Add(new CardPlace(
                    card.Card,
                    position,
                    cardWidth,
                    isDimmed: card.Pose == HandCardPose.Dimmed,
                    isPlayed: card.Pose == HandCardPose.Played,
                    entersAfterSeconds: entersAfter));
            }
        }

        private static float Offset(HandCardPose pose) => pose switch
        {
            HandCardPose.Raised => RaisedOffset,
            HandCardPose.Selected or HandCardPose.Played => SelectedOffset,
            _ => 0f
        };
    }
}
