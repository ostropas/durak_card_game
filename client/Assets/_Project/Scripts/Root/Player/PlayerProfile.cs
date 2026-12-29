namespace Durak.Client.Root.Player
{
    public sealed class PlayerProfile
    {
        public PlayerProfile(string name, int rating)
        {
            Name = name;
            Rating = rating;
        }

        public string Name { get; }
        public int Rating { get; }
    }
}
