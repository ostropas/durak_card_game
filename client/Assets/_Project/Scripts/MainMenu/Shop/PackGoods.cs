namespace Durak.Client.MainMenu.Shop
{
    public sealed record PackGoods
    {
        public PackGoods(int crystals, string price, bool isAvailable)
        {
            Crystals = crystals;
            Price = price;
            IsAvailable = isAvailable;
        }

        public int Crystals { get; }
        public string Price { get; }
        public bool IsAvailable { get; }
    }
}
