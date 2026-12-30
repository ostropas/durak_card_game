namespace Durak.Contracts
{
    /// <summary>A running event: a table worth playing at while it lasts.</summary>
    /// <param name="Id">Names this run of the event: when it comes back, it has another id.</param>
    /// <param name="Theme">The name and the picture to show.</param>
    /// <param name="Table">The table to play at, with the prize it pays during the event.</param>
    /// <param name="UsualPrize">The prize of the table without the event; null when the event does not raise it.</param>
    /// <param name="TurnSeconds">The time a player has for a turn at the table.</param>
    /// <param name="RemainingSeconds">What is left at the moment of the answer, rounded up: when it runs out, the event is over or its table has closed.</param>
    public sealed record CatalogEvent(
        int Id,
        EventTheme Theme,
        CatalogTable Table,
        long? UsualPrize,
        int TurnSeconds,
        int RemainingSeconds);
}
