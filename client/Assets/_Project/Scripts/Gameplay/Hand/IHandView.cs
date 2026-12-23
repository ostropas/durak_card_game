using System.Collections.Generic;
using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Hand
{
    public interface IHandView
    {
        Observable<Card> CardTapped { get; }
        void Show(IReadOnlyList<HandCard> cards);
    }
}
