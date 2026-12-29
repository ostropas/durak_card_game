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

        public static bool ReachesTable(Vector2 travel, float seconds, float cardHeight)
        {
            var isFlick = seconds <= LongestFlickSeconds && travel.y >= ShortestFlick && travel.y > Mathf.Abs(travel.x);
            return isFlick || travel.y >= cardHeight / 2f;
        }

        public void Follow(Vector2 finger) => Card.Carry(_cardFrom + finger - _fingerFrom);

        public bool ReachesTable(Vector2 finger, float now) => ReachesTable(finger - _fingerFrom, now - _startedAt, Card.Width * CardView.Aspect);
    }
}
