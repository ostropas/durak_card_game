using System.Collections.Generic;
using Durak.Client.Gameplay.Match;

namespace Durak.Client.Gameplay.Table
{
    public interface ITableView
    {
        void Show(IReadOnlyList<TableCard> cards, TransferOffer? transfer, MatchMotion motion);
    }
}
