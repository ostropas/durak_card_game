using Durak.Domain;
using Durak.Matches;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using static Durak.Server.IntegrationTests.Support.TestGrants;
using static Durak.Server.IntegrationTests.Support.TestPlayers;

namespace Durak.Server.IntegrationTests;

public sealed class TableStakeTests
{
    private const long Entry = 300;
    private const long Prize = 500;

    private static readonly DateTimeOffset Start = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Deal_ChargesTheEntryToEveryPlayer()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var match = Guid.NewGuid();

        var charged = await DealAsync(server, match, await server.AddTableAsync(Entry, Prize), alice, bob);

        Assert.Equal((700, 1000, 1), await StandingAsync(server, alice));
        Assert.Equal((700, 1000, 1), await StandingAsync(server, bob));
        Assert.Equal(
            new[] { (alice, 700L, 1), (bob, 700L, 1) }.OrderBy(player => player.Item1.Value),
            charged.Select(player => (player.Player, player.Profile.Coins, player.Profile.Version)).OrderBy(player => player.Player.Value));
        Assert.Equal([(GrantSource.MatchEntry, match.ToString(), -Entry), (GrantSource.MatchEntry, match.ToString(), -Entry)], await GrantsAsync(server));
    }

    [Fact]
    public async Task Bot_PaysNoEntry()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");

        var charged = await DealAsync(server, Guid.NewGuid(), await server.AddTableAsync(Entry, Prize), null, alice);

        Assert.Equal(alice, Assert.Single(charged).Player);
        Assert.Single(await GrantsAsync(server));
    }

    [Fact]
    public async Task DealAtAFreeTable_ChangesNoWallet()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");

        var charged = await DealAsync(server, Guid.NewGuid(), await server.AddTableAsync(0, 40), alice, null);

        Assert.Empty(charged);
        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Empty(await GrantsAsync(server));
    }

    [Fact]
    public async Task RepeatedDeal_ChargesNothingMore()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var table = await server.AddTableAsync(Entry, Prize);
        var match = Guid.NewGuid();
        await DealAsync(server, match, table, alice, bob);

        await Assert.ThrowsAsync<DbUpdateException>(() => DealAsync(server, match, table, alice, bob));

        Assert.Equal((700, 1000, 1), await StandingAsync(server, alice));
        Assert.Equal((700, 1000, 1), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task DealThatFailsHalfway_ChargesNobody()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var table = await server.AddTableAsync(Entry, Prize);
        var match = Guid.NewGuid();
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        await Assert.ThrowsAsync<DbUpdateException>(() => DealAsync(server, match, table, alice, bob));

        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Equal((1000, 1000, 0), await StandingAsync(server, bob));
        Assert.False(await database.Matches.AnyAsync());

        await DealAsync(server, match, table, alice, bob);

        Assert.Equal((700, 1000, 1), await StandingAsync(server, alice));
        Assert.Equal((700, 1000, 1), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task DealOnePlayerCannotPay_ChargesNobody()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var table = await server.AddTableAsync(Entry, Prize);
        await SetCoinsAsync(server, bob, Entry - 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => DealAsync(server, Guid.NewGuid(), table, alice, bob));

        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Equal((Entry - 1, 1000, 0), await StandingAsync(server, bob));
        Assert.Null(await server.Log.FindUnfinishedAsync(alice, CancellationToken.None));
    }

    [Fact]
    public async Task DealsAtTheSameTime_NeverSpendMoreThanThePlayerHas()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var table = await server.AddTableAsync(Entry, Prize);

        var failures = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Record.ExceptionAsync(() => DealAsync(server, Guid.NewGuid(), table, alice, null))));

        Assert.Equal(5, failures.OfType<InvalidOperationException>().Count());
        Assert.Equal((100, 1000, 3), await StandingAsync(server, alice));
    }

    [Fact]
    public async Task Match_PaysThePrizeItWasDealtWith()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var table = await server.AddTableAsync(Entry, Prize);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await DealAsync(server, first, table, alice, bob);
        await using var database = server.OpenDatabase();
        await database.Tables.Where(row => row.Id == table).ExecuteUpdateAsync(set => set.SetProperty(row => row.Prize, Prize + 60));
        await DealAsync(server, second, table, alice, bob);

        var before = await server.Matches.RecordAsync(Result(first, alice, SeatOutcome.Won, bob, SeatOutcome.Lost));
        var after = await server.Matches.RecordAsync(Result(second, alice, SeatOutcome.Won, bob, SeatOutcome.Lost));

        Assert.Equal((Prize, Prize + 60), (before.Single(reward => reward.Player == alice).Prize, after.Single(reward => reward.Player == alice).Prize));
        Assert.Equal(1000 - (2 * Entry) + (2 * Prize) + 60, (await StandingAsync(server, alice)).Coins);
        Assert.Equal(1000 - (2 * Entry), (await StandingAsync(server, bob)).Coins);
    }

    [Fact]
    public async Task Draw_ReturnsEachEntryOnceAndIsNoPrize()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var match = Guid.NewGuid();
        await DealAsync(server, match, await server.AddTableAsync(Entry, Prize), alice, bob);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => server.Matches.RecordAsync(Result(match, alice, SeatOutcome.Drawn, bob, SeatOutcome.Drawn))));

        Assert.All(answers, rewards => Assert.Equal([(0, 1000), (0, 1000)], rewards.Select(reward => (reward.Prize, reward.Profile.Coins))));
        Assert.Equal((1000, 1000, 2), await StandingAsync(server, alice));
        Assert.Equal((1000, 1000, 2), await StandingAsync(server, bob));
        Assert.Equal(2, (await GrantsAsync(server)).Count(grant => grant == (GrantSource.MatchRefund, match.ToString(), Entry)));
    }

    [Fact]
    public async Task VoidMatch_ReturnsEachEntryOnce()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var match = Guid.NewGuid();
        await DealAsync(server, match, await server.AddTableAsync(Entry, Prize), alice, bob);

        var refunded = await server.Log.TryVoidAsync(match, 1, CancellationToken.None);
        var again = await server.Log.TryVoidAsync(match, 2, CancellationToken.None);

        Assert.Equal([(1000, 2), (1000, 2)], refunded?.Select(player => (player.Profile.Coins, player.Profile.Version)));
        Assert.Null(again);
        Assert.Equal((1000, 1000, 2), await StandingAsync(server, alice));
        Assert.Equal((1000, 1000, 2), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task VoidThatFailsHalfway_LeavesTheMatchToTheNextTry()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var match = Guid.NewGuid();
        await DealAsync(server, match, await server.AddTableAsync(Entry, Prize), alice, bob);
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        await Assert.ThrowsAsync<DbUpdateException>(() => server.Log.TryVoidAsync(match, 1, CancellationToken.None));

        Assert.Equal((700, 1000, 1), await StandingAsync(server, alice));
        Assert.Equal(0, (await server.Log.FindUnfinishedAsync(alice, CancellationToken.None))?.StateVersion);

        Assert.NotNull(await server.Log.TryVoidAsync(match, 1, CancellationToken.None));

        Assert.Equal((1000, 1000, 2), await StandingAsync(server, alice));
        Assert.Equal((1000, 1000, 2), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task MatchVoidedWhileItsResultIsBeingStored_KeepsTheResult()
    {
        using var server = new TestServer();
        var (alice, bob) = (await SignUpAsync(server, "alice"), await SignUpAsync(server, "bob"));
        var match = Guid.NewGuid();
        await DealAsync(server, match, await server.AddTableAsync(Entry, Prize), alice, bob);
        await using var database = server.OpenDatabase();
        await using var held = await HoldGrantsAsync(database);

        var recording = server.Matches.RecordAsync(Result(match, alice, SeatOutcome.Won, bob, SeatOutcome.Lost));
        await WaitUntilWritesAreHeldAsync(database, 1);
        var voiding = server.Log.TryVoidAsync(match, 1, CancellationToken.None);
        await WaitUntilWritesAreHeldAsync(database, 2);
        await held.RollbackAsync();
        await recording;

        Assert.Null(await voiding);
        Assert.Equal((1200, 1016, 2), await StandingAsync(server, alice));
        Assert.Equal((700, 984, 2), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task Bot_PlaysAtTheRatingItsTableOpensAt()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        await SetRatingAsync(server, alice, 1400);
        var match = Guid.NewGuid();
        await DealAsync(server, match, await server.AddTableAsync(Entry, Prize, minRating: 1400), alice, null);

        await server.Matches.RecordAsync(Result(match, alice, SeatOutcome.Won, null, SeatOutcome.Lost));

        Assert.Equal((1200, 1416, 2), await StandingAsync(server, alice));
    }

    private static Task<IReadOnlyList<ChangedProfile>> DealAsync(TestServer server, Guid match, int table, params PlayerId?[] seats)
    {
        return server.Log.OpenAsync(new MatchHeader(match, new byte[SeededRandomSource.SeedLength], Start, seats, new MatchTable(table, TimeSpan.FromSeconds(30))), CancellationToken.None);
    }

    private static MatchResult Result(Guid match, PlayerId? first, SeatOutcome firstOutcome, PlayerId? second, SeatOutcome secondOutcome)
    {
        return new MatchResult(match, Start.AddMinutes(5), [new SeatResult(first, firstOutcome), new SeatResult(second, secondOutcome)]);
    }

    private static async Task<List<(GrantSource Source, string Id, long Coins)>> GrantsAsync(TestServer server)
    {
        await using var database = server.OpenDatabase();
        return [.. (await database.RewardGrants.AsNoTracking().ToListAsync()).Select(grant => (grant.SourceType, grant.SourceId, grant.Coins))];
    }
}
