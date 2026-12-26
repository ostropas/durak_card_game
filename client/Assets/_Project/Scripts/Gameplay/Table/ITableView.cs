using System.Collections.Generic;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using R3;

namespace Durak.Client.Gameplay.Table
{
    public interface ITableView
    {
        Observable<Card> CardTapped { get; }
        void Show(IReadOnlyList<TableCard> cards, MatchMotion motion);
    }
}
