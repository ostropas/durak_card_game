using Durak.Contracts;

namespace Durak.Client.Root.Player
{
    public sealed class PlayerProfile
    {
        public PlayerProfile(string name, AvatarId avatar, int rating)
        {
            Name = name;
            Avatar = avatar;
            Rating = rating;
        }

        public string Name { get; }
        public AvatarId Avatar { get; }
        public int Rating { get; }
    }
}
