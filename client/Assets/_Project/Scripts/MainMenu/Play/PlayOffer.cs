namespace Durak.Client.MainMenu.Play
{
    public sealed record PlayOffer
    {
        private PlayOffer(bool isAvailable, string entry, string reason, string detail)
        {
            IsAvailable = isAvailable;
            Entry = entry;
            Reason = reason;
            Detail = detail;
        }

        public bool IsAvailable { get; }
        public string Entry { get; }
        public string Reason { get; }
        public string Detail { get; }

        public static PlayOffer Available(string entry) => new(true, entry, string.Empty, string.Empty);

        public static PlayOffer Unavailable(string reason, string detail = "") => new(false, string.Empty, reason, detail);
    }
}
