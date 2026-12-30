using Durak.Contracts;
using UnityEngine;

namespace Durak.Client.MainMenu.Shop
{
    public sealed record LookGoods
    {
        public LookGoods(LookId look, Sprite picture, LookState state, string tag, Currency? priceIn)
        {
            Look = look;
            Picture = picture;
            State = state;
            Tag = tag;
            PriceIn = priceIn;
        }

        public LookId Look { get; }
        public Sprite Picture { get; }
        public LookState State { get; }
        public string Tag { get; }
        public Currency? PriceIn { get; }
    }
}
