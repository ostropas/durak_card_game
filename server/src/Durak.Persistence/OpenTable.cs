namespace Durak.Persistence;

public sealed record OpenTable(Table Table, ScheduledEvent? Event)
{
    public long Prize => Table.PrizeDuring(Event);

    public DateTimeOffset? EventEndsAt => Table.ClosesAt < Event?.EndsAt ? Table.ClosesAt : Event?.EndsAt;
}
