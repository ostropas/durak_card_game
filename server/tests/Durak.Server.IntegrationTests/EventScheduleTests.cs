using Durak.Contracts;
using Durak.Matches;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Durak.Server.IntegrationTests.Support.TestCatalog;

namespace Durak.Server.IntegrationTests;

public sealed class EventScheduleTests
{
    private const long Entry = 300;
    private const long Prize = 500;

    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    [Fact]
    public async Task EventOnlyTable_IsInTheCatalogOnlyWhileItsEventRuns()
    {
        using var server = new TestServer();
        var starts = server.Time.GetUtcNow() + Hour;
        var table = await server.AddTableAsync(Entry, Prize, minRating: 1100, turnSeconds: 12, eventOnly: true);
        var blitz = await server.AddEventAsync(table, starts, starts + Hour, theme: EventTheme.Blitz);

        var before = await ReadCatalogAsync(server);
        server.Time.SetUtcNow(starts);
        var first = await ReadCatalogAsync(server);
        server.Time.Advance(Hour - TimeSpan.FromSeconds(1.5));
        var last = await ReadCatalogAsync(server);
        server.Time.SetUtcNow(starts + Hour);
        var after = await ReadCatalogAsync(server);

        var running = new CatalogEvent(blitz, EventTheme.Blitz, new CatalogTable(table, Entry, Prize, 1100), UsualPrize: null, TurnSeconds: 12, RemainingSeconds: 3600);
        Assert.Equal([[], [running], [running with { RemainingSeconds = 2 }], []], new[] { before, first, last, after }.Select(catalog => catalog.Events));
        Assert.All([before, first, last, after], catalog => Assert.DoesNotContain(catalog.Tables, row => row.Id == table));
    }

    [Fact]
    public async Task HappyHour_RaisesThePrizeInBothListsWhileItRuns()
    {
        using var server = new TestServer();
        var starts = server.Time.GetUtcNow() + Hour;
        var table = await server.AddTableAsync(Entry, Prize);
        var happyHour = await server.AddEventAsync(table, starts, starts + Hour, boostPrize: Prize + 60, theme: EventTheme.HappyHour);

        var before = await ReadCatalogAsync(server);
        server.Time.Advance(Hour);
        var during = await ReadCatalogAsync(server);
        server.Time.Advance(Hour);
        var after = await ReadCatalogAsync(server);

        var usual = new CatalogTable(table, Entry, Prize, null);
        var raised = usual with { Prize = Prize + 60 };
        Assert.Equal([usual, raised, usual], new[] { before, during, after }.Select(catalog => catalog.Tables.Single(row => row.Id == table)));
        Assert.Equal(new CatalogEvent(happyHour, EventTheme.HappyHour, raised, UsualPrize: Prize, TurnSeconds: 30, RemainingSeconds: 3600), Assert.Single(during.Events));
        Assert.Empty(before.Events.Concat(after.Events));
    }

    [Fact]
    public async Task Events_AreSortedByTheirEnd()
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var last = await server.AddEventAsync(await server.AddTableAsync(0, 40), now, now + (3 * Hour));
        var second = await server.AddEventAsync(await server.AddTableAsync(700, 1300), now, now + (2 * Hour));
        var third = await server.AddEventAsync(await server.AddTableAsync(100, 180), now, now + (2 * Hour));
        var first = await server.AddEventAsync(await server.AddTableAsync(900, 1700), now, now + Hour);

        var catalog = await ReadCatalogAsync(server);

        Assert.Equal([first, second, third, last], catalog.Events.Select(running => running.Id));
    }

    [Fact]
    public async Task EventOfATableThatClosesFirst_EndsWithItsTable()
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var other = await server.AddEventAsync(await server.AddTableAsync(Entry, Prize), now, now + (2 * Hour));
        var cutShort = await server.AddEventAsync(await server.AddTableAsync(Entry, Prize, closesAt: now + Hour), now, now + (3 * Hour));

        var before = await ReadCatalogAsync(server);
        server.Time.Advance(Hour);
        var after = await ReadCatalogAsync(server);

        Assert.Equal([(cutShort, 3600), (other, 7200)], before.Events.Select(running => (running.Id, running.RemainingSeconds)));
        Assert.Equal([(other, 3600)], after.Events.Select(running => (running.Id, running.RemainingSeconds)));
    }

    [Fact]
    public async Task EventsBackToBack_FollowEachOther()
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var table = await server.AddTableAsync(Entry, Prize, eventOnly: true);
        var second = await server.AddEventAsync(table, now + Hour, now + (2 * Hour));
        var first = await server.AddEventAsync(table, now, now + Hour);

        var before = await ReadCatalogAsync(server);
        server.Time.Advance(Hour);
        var after = await ReadCatalogAsync(server);

        Assert.Equal(first, Assert.Single(before.Events).Id);
        Assert.Equal(second, Assert.Single(after.Events).Id);
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(120, 180)]
    [InlineData(70, 110)]
    [InlineData(0, 240)]
    public async Task EventThatOverlapsAnotherOfItsTable_IsRefusedByTheDatabase(int startMinutes, int endMinutes)
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var table = await server.AddTableAsync(Entry, Prize);
        await server.AddEventAsync(table, now.AddMinutes(59), now.AddMinutes(121));

        await AssertRefusedAsync(PostgresErrorCodes.ExclusionViolation, () => server.AddEventAsync(table, now.AddMinutes(startMinutes), now.AddMinutes(endMinutes)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task EventThatDoesNotEndAfterItStarts_IsRefusedByTheDatabase(int minutes)
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var table = await server.AddTableAsync(Entry, Prize);

        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => server.AddEventAsync(table, now, now.AddMinutes(minutes)));
    }

    [Theory]
    [InlineData(100, 180, 180)]
    [InlineData(100, 180, 200)]
    [InlineData(0, 50, 50)]
    public async Task BoostOutsideTheRules_IsRefusedByTheDatabase(long entry, long prize, long boost)
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var table = await server.AddTableAsync(entry, prize);
        var scheduled = await server.AddEventAsync(table, now + Hour, now + (2 * Hour), boostPrize: prize + 1);
        await using var database = server.OpenDatabase();

        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => server.AddEventAsync(table, now, now + Hour, boostPrize: boost));
        var edit = await Assert.ThrowsAsync<PostgresException>(() =>
            database.Events.Where(row => row.Id == scheduled).ExecuteUpdateAsync(set => set.SetProperty(row => row.BoostPrize, boost)));

        Assert.Equal(PostgresErrorCodes.CheckViolation, edit.SqlState);
    }

    [Theory]
    [InlineData(100, 180, 199)]
    [InlineData(0, 50, 100)]
    public async Task BoostWithinTheRules_IsPaid(long entry, long prize, long boost)
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();

        await server.AddEventAsync(await server.AddTableAsync(entry, prize), now, now + Hour, boostPrize: boost);

        Assert.Equal(boost, Assert.Single((await ReadCatalogAsync(server)).Events).Table.Prize);
    }

    [Fact]
    public async Task ThemeNobodyKnows_IsRefusedByTheDatabase()
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        await server.AddEventAsync(await server.AddTableAsync(Entry, Prize), now, now + Hour);
        await using var database = server.OpenDatabase();

        var failure = await Assert.ThrowsAsync<PostgresException>(() => database.Database.ExecuteSqlAsync($"UPDATE events SET theme = 'Weekends'"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
    }

    [Fact]
    public async Task EventThatWasPlayed_CannotBeDeleted()
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();
        var table = await server.AddTableAsync(0, 60);
        await server.AddEventAsync(table, now, now + Hour);
        var alice = await TestPlayers.SignUpAsync(server, "alice");
        await server.Log.OpenAsync(new MatchHeader(Guid.NewGuid(), [1, 2, 3], now, [alice, null], new MatchTable(table, TimeSpan.FromSeconds(30))), CancellationToken.None);
        await using var database = server.OpenDatabase();

        await Assert.ThrowsAsync<PostgresException>(() => database.Events.ExecuteDeleteAsync());

        Assert.Equal(1, await database.Matches.CountAsync());
    }

    private static async Task AssertRefusedAsync(string sqlState, Func<Task> write)
    {
        var failure = await Assert.ThrowsAsync<DbUpdateException>(write);
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }
}
