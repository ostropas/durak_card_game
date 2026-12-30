using Durak.Contracts;

namespace Durak.Client.Root.Player
{
    public sealed class PlayerProfile
    {
        public PlayerProfile(string name, AvatarId avatar, int rating, LookId cardBack = LookId.EmeraldBack, LookId felt = LookId.GreenFelt)
        {
            Name = name;
            Avatar = avatar;
            Rating = rating;
            CardBack = cardBack;
            Felt = felt;
        }

        public string Name { get; }
        public AvatarId Avatar { get; }
        public int Rating { get; }
        public LookId CardBack { get; }
        public LookId Felt { get; }

        public bool Uses(LookId look) => look == CardBack || look == Felt;
    }
}
