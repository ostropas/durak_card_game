using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    public sealed class CardSwipe
    {
        private const float LongestFlickSeconds = 0.3f;
        private const float ShortestFlick = 90f;

        private readonly Vector2 _cardFrom;
        private readonly Vector2 _fingerFrom;
        private readonly float _startedAt;

        public CardSwipe(CardView card, int fingerId, Vector2 fingerFrom, float startedAt)
        {
            Card = card;
            FingerId = fingerId;
            _cardFrom = card.transform.localPosition;
            _fingerFrom = fingerFrom;
            _startedAt = startedAt;
        }

        public CardView Card { get; }
        public int FingerId { get; }

        public static SwipeReach Reach(Vector2 travel, float seconds, float cardHeight)
        {
            if (travel.y >= cardHeight / 2f)
            {
                return SwipeReach.Table;
            }

            var isFlick = seconds <= LongestFlickSeconds && travel.y >= ShortestFlick && travel.y > Mathf.Abs(travel.x);
            return isFlick ? SwipeReach.FlickedUp : SwipeReach.Hand;
        }

        public void Follow(Vector2 finger) => Card.Carry(_cardFrom + finger - _fingerFrom);

        public SwipeReach Reach(Vector2 finger, float now) => Reach(finger - _fingerFrom, now - _startedAt, Card.Width * CardView.Aspect);
    }
}
