using System.Collections.Generic;
using System.Linq;
using Durak.Client.UI.Looks;
using Durak.Contracts;

namespace Durak.Client.MainMenu.Shop
{
    public sealed class ShopContent
    {
        private readonly ShelfLook[] _looks;

        public ShopContent(ShopResponse answer, LookPictures pictures)
        {
            CrystalPacks = answer.Offers.Where(static offer => offer is { Currency: Currency.Money, Crystals: not null }).ToArray();

            var lookOffers = answer.Offers
                .Where(static offer => offer is { Currency: Currency.Coins or Currency.Crystals, Look: not null })
                .ToArray();
            var ownedAndNotOnSale = answer.OwnedLooks
                .Where(look => lookOffers.All(offer => offer.Look != look))
                .OrderBy(static look => look)
                .Select(static look => new ShelfLook(look, null, isOwned: true));
            var onSale = lookOffers.Select(offer => new ShelfLook(offer.Look.Value, offer, answer.OwnedLooks.Contains(offer.Look.Value)));
            _looks = ownedAndNotOnSale.Concat(onSale).Where(shown => pictures.Has(shown.Look)).ToArray();
            CardBacks = _looks.Where(static shown => LookRules.KindOf(shown.Look) == LookKind.CardBack).ToArray();
            Felts = _looks.Where(static shown => LookRules.KindOf(shown.Look) == LookKind.Felt).ToArray();
        }

        public IReadOnlyList<ShopOffer> CrystalPacks { get; }
        public IReadOnlyList<ShelfLook> CardBacks { get; }
        public IReadOnlyList<ShelfLook> Felts { get; }

        public ShelfLook FindOrNull(LookId look) => _looks.FirstOrDefault(shown => shown.Look == look);
    }
}
