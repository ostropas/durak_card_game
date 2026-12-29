using Durak.Contracts;

namespace Durak.Client.Gameplay.Hand
{
    public enum HandCardPose
    {
        Dimmed,
        Resting,
        Raised,
        Selected,
        Played
    }

    public readonly struct HandCard
    {
        public HandCard(Card card, HandCardPose pose)
        {
            Card = card;
            Pose = pose;
        }

        public Card Card { get; }
        public HandCardPose Pose { get; }

        public override string ToString() => $"{Card.Rank} of {Card.Suit}: {Pose}";
    }
}
