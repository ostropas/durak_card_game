using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    public readonly struct CardPlace
    {
        public CardPlace(Card card, Vector2 position, float width, bool isDimmed = false, bool isHighlighted = false, bool isPlayed = false, float tiltDegrees = 0f, float entersAfterSeconds = 0f)
        {
            Card = card;
            Position = position;
            Width = width;
            TiltDegrees = tiltDegrees;
            EntersAfterSeconds = entersAfterSeconds;
            IsDimmed = isDimmed;
            IsHighlighted = isHighlighted;
            IsPlayed = isPlayed;
        }

        public Card Card { get; }
        public Vector2 Position { get; }
        public float Width { get; }
        public float TiltDegrees { get; }
        public float EntersAfterSeconds { get; }
        public bool IsDimmed { get; }
        public bool IsHighlighted { get; }
        public bool IsPlayed { get; }
    }
}
