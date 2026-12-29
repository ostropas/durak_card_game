using Durak.Contracts;

namespace Durak.Client.Gameplay.Cards
{
    public readonly struct CardDrop
    {
        public CardDrop(Card card, Card ontoOrNull, bool isOverTable)
        {
            Card = card;
            OntoOrNull = ontoOrNull;
            IsOverTable = isOverTable;
        }

        public Card Card { get; }
        public Card OntoOrNull { get; }
        public bool IsOverTable { get; }
    }
}
