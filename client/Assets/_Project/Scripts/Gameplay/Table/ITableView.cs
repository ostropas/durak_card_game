using System.Collections.Generic;
using Durak.Client.Gameplay.Match;

namespace Durak.Client.Gameplay.Table
{
    public interface ITableView
    {
        void Show(IReadOnlyList<TableCard> cards, MatchMotion motion);
    }
}
