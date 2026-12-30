using Durak.Contracts;

namespace Durak.Client.MainMenu.Shop
{
    public sealed record ShelfLook
    {
        public ShelfLook(LookId look, ShopOffer offerOrNull, bool isOwned)
        {
            Look = look;
            OfferOrNull = offerOrNull;
            IsOwned = isOwned;
        }

        public LookId Look { get; }
        public ShopOffer OfferOrNull { get; }
        public bool IsOwned { get; }
    }
}
