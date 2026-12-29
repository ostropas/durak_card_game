namespace Durak.Client.MainMenu.Home
{
    public sealed class TableOffer
    {
        public TableOffer(int entry, int prize, int openingRating = 0)
        {
            Entry = entry;
            Prize = prize;
            OpeningRating = openingRating;
        }

        public int Entry { get; }
        public int Prize { get; }
        public int OpeningRating { get; }
    }
}
