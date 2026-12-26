using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.Gameplay.Cards
{
    public readonly struct CardPlace
    {
        public CardPlace(Card card, Vector2 position, float width, bool isDimmed = false, bool isHighlighted = false)
        {
            Card = card;
            Position = position;
            Width = width;
            IsDimmed = isDimmed;
            IsHighlighted = isHighlighted;
        }

        public Card Card { get; }
        public Vector2 Position { get; }
        public float Width { get; }
        public bool IsDimmed { get; }
        public bool IsHighlighted { get; }
    }
}
