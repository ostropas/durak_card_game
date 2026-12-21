namespace Durak.Client.Root.Player
{
    public sealed class PlayerProfile
    {
        public PlayerProfile(string name, int level, float levelProgress, int rating)
        {
            Name = name;
            Level = level;
            LevelProgress = levelProgress;
            Rating = rating;
        }

        public string Name { get; }
        public int Level { get; }
        public float LevelProgress { get; }
        public int Rating { get; }
    }
}
