using Durak.Contracts;

namespace Durak.Client.MainMenu.Shop
{
    public sealed class LookSelection
    {
        public LookId Look { get; private set; }

        public void Select(LookId look) => Look = look;
    }
}
