using Durak.Contracts;

namespace Durak.Client.MainMenu.Shop
{
    public sealed record LookAction
    {
        public LookAction(LookActionKind kind, string title, string hint = "", Currency? priceIn = null)
        {
            Kind = kind;
            Title = title;
            Hint = hint;
            PriceIn = priceIn;
        }

        public LookActionKind Kind { get; }
        public string Title { get; }
        public string Hint { get; }
        public Currency? PriceIn { get; }
    }
}
