using Durak.Contracts;
using Durak.Persistence;

namespace Durak.Server;

internal static class TablesEndpoint
{
    public static async Task<TablesResponse> GetAsync(TableStore tables, TimeProvider time, CancellationToken aborted)
    {
        var now = time.GetUtcNow();
        var open = await tables.ListOpenAsync(now, aborted);
        return new TablesResponse(
            [.. open.Where(offer => !offer.Table.EventOnly).Select(ToCatalogTable)],
            [.. from offer in open
                where offer.Event != null
                orderby offer.EventEndsAt, offer.Event!.Id
                select ToCatalogEvent(offer, offer.Event!, now)]);
    }

    private static CatalogTable ToCatalogTable(OpenTable offer)
    {
        return new CatalogTable(offer.Table.Id, offer.Table.Entry, offer.Prize, offer.Table.MinRating);
    }

    private static CatalogEvent ToCatalogEvent(OpenTable offer, ScheduledEvent running, DateTimeOffset now)
    {
        return new CatalogEvent(
            running.Id,
            running.Theme,
            ToCatalogTable(offer),
            running.BoostPrize is null ? null : offer.Table.Prize,
            offer.Table.TurnSeconds,
            (int)Math.Ceiling((offer.EventEndsAt!.Value - now).TotalSeconds));
    }
}
