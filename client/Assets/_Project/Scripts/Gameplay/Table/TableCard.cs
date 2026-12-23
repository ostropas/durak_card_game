using Durak.Contracts;

namespace Durak.Client.Gameplay.Table
{
    public readonly struct TableCard
    {
        public TableCard(Card attack, Card defense, bool isTarget)
        {
            Attack = attack;
            Defense = defense;
            IsTarget = isTarget;
        }

        public Card Attack { get; }
        public Card Defense { get; }

        // The selected hand card can beat it.
        public bool IsTarget { get; }
    }
}
