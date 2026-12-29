using System.Collections.Generic;

namespace Durak.Client.MainMenu.Home
{
    public sealed class TableCatalog
    {
        // The server has no tables yet: every one of these starts the same match, without its entry and its prize.
        public static readonly TableCatalog Sample = new(
            new TableOffer(entry: 0, prize: 50),
            new TableOffer(entry: 100, prize: 180),
            new TableOffer(entry: 500, prize: 900, openingRating: 1100),
            new TableOffer(entry: 2000, prize: 3600, openingRating: 1300));

        public TableCatalog(params TableOffer[] tables) => Tables = tables;

        public IReadOnlyList<TableOffer> Tables { get; }
    }
}
