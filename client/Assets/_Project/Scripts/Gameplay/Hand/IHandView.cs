using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Hand
{
    public interface IHandView
    {
        Observable<Card> CardTapped { get; }
        Observable<Card> CardPickedUp { get; }
        Observable<Card> CardPutBack { get; }
        Observable<CardDrop> CardDropped { get; }
        void Show(IReadOnlyList<HandCard> cards, MatchMotion motion);
        void TakeFromFingers();
    }
}
