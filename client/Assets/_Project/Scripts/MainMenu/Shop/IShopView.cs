using System.Collections.Generic;
using Durak.Contracts;
using R3;

namespace Durak.Client.MainMenu.Shop
{
    public interface IShopView
    {
        Observable<int> PackClicked { get; }
        Observable<LookId> LookClicked { get; }

        void ShowMessage(string message);
        void ShowGoods(IReadOnlyList<PackGoods> packs, IReadOnlyList<LookGoods> cardBacks, IReadOnlyList<LookGoods> felts);
        void ScrollToCrystals();
    }
}
