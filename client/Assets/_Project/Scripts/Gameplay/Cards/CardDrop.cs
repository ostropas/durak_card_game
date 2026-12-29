using Durak.Contracts;

namespace Durak.Client.Gameplay.Cards
{
    public readonly struct CardDrop
    {
        public CardDrop(Card card, Card ontoOrNull)
        {
            Card = card;
            OntoOrNull = ontoOrNull;
        }

        public Card Card { get; }
        public Card OntoOrNull { get; }
    }
}
