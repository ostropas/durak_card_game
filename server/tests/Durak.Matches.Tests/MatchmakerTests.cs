using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchmakerTests : IDisposable
{
    private const int FreeTable = 3;
    private const int DearTable = 8;
    private const int ClosedTable = 9;

    private static readonly TimeSpan BotDelay = TimeSpan.FromSeconds(10);

    private static readonly PlayerId Carol = new(new Guid(3, 0, 0, new byte[8]));

    private readonly object _alicesPhone = new();
    private readonly object _bobsPhone = new();
    private readonly object _carolsPhone = new();
    private readonly Inboxes _inboxes = new();
    private readonly FakeTimeProvider _time = new();
    private readonly StubTables _tables = new(
        new TableTerms(new MatchTable(FreeTable, TurnTime), Entry: 0, MinRating: null),
        new TableTerms(new MatchTable(DearTable, TurnTime), Entry: 500, MinRating: 1100));
    private readonly StubProfiles _profiles = new() { Profile = new PlayerProfile("Player", Coins: 500, Rating: 1100, Version: 0, AvatarId.Gentleman, Crystals: 0, LookId.EmeraldBack, LookId.GreenFelt) };
    private readonly MatchRegistry _matches;
    private readonly Matchmaker _matchmaker;

    public MatchmakerTests()
    {
        var options = new MatchOptions { BotDelay = BotDelay };
        _matches = new MatchRegistry(_inboxes, new MemoryMatchLog(), new StubMatchResults(), _time, options, NullLogger<MatchRegistry>.Instance);
        _matchmaker = new Matchmaker(_matches, _tables, _profiles, _time, options);
    }

    public void Dispose()
    {
        _matches.Dispose();
    }

    [Fact]
    public async Task TwoPlayers_AreSeatedTogetherAtOnce()
    {
        await JoinAsync(Alice, _alicesPhone);
        await JoinAsync(Bob, _bobsPhone);

        var alice = await MatchAsync(Alice);
        var bob = await MatchAsync(Bob);
        Assert.Equal(alice.MatchId, bob.MatchId);
        Assert.Equal((TestProfiles.Alices, TestProfiles.Bobs), (alice.Seats[alice.Seat].Player, alice.Seats[1 - alice.Seat].Player));
        Assert.Equal((TestProfiles.Bobs, TestProfiles.Alices), (bob.Seats[bob.Seat].Player, bob.Seats[1 - bob.Seat].Player));
    }

    [Fact]
    public async Task LonePlayer_GetsABotAfterTheDelay()
    {
        await JoinAsync(Alice, _alicesPhone);

        _time.Advance(BotDelay - TimeSpan.FromMilliseconds(1));
        Assert.Null(_matches.FindMatch(Alice));
        _time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Contains(new MatchSeat(IsBot: true), (await MatchAsync(Alice)).Seats);
    }

    [Fact]
    public async Task PlayerWhoLeft_IsNeitherSeatedNorGivenABot()
    {
        await JoinAsync(Alice, _alicesPhone);
        _matchmaker.Leave(_alicesPhone);

        await JoinAsync(Bob, _bobsPhone);
        _time.Advance(BotDelay);

        Assert.Null(_matches.FindMatch(Alice));
        Assert.NotNull(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task PlayerWhoAsksTwice_WaitsAnewAndNeverPlaysThemselves()
    {
        await JoinAsync(Alice, _alicesPhone);
        _time.Advance(BotDelay / 2);
        await JoinAsync(Alice, _alicesPhone);
        _time.Advance(BotDelay / 2);
        Assert.Null(_matches.FindMatch(Alice));

        await JoinAsync(Bob, _bobsPhone);

        Assert.Equal((await MatchAsync(Alice)).MatchId, (await MatchAsync(Bob)).MatchId);
    }

    [Fact]
    public async Task OldConnectionClosingLate_DoesNotStopTheSearchOfTheNewOne()
    {
        await JoinAsync(Alice, _alicesPhone);
        await JoinAsync(Alice, new object());

        _matchmaker.Leave(_alicesPhone);
        _time.Advance(BotDelay);

        Assert.NotNull(_matches.FindMatch(Alice));
    }

    [Fact]
    public async Task PlayerInAMatch_ReturnsToItAndTakesNoOpponent()
    {
        await JoinAsync(Alice, _alicesPhone);
        _time.Advance(BotDelay);
        var match = await MatchAsync(Alice);

        await JoinAsync(Alice, _alicesPhone);
        await JoinAsync(Bob, _bobsPhone);

        Assert.Equal(match.MatchId, (await MatchAsync(Alice)).MatchId);
        Assert.Null(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task ThirdPlayer_WaitsForAnotherMatch()
    {
        await JoinAsync(Alice, _alicesPhone);
        await JoinAsync(Bob, _bobsPhone);
        await JoinAsync(Carol, _carolsPhone);

        var first = await MatchAsync(Alice);
        _time.Advance(BotDelay);

        Assert.Equal(first.MatchId, _matches.FindMatch(Alice));
        Assert.NotEqual(first.MatchId, (await MatchAsync(Carol)).MatchId);
    }

    [Fact]
    public async Task PlayersAtDifferentTables_AreNotSeatedTogether()
    {
        await JoinAsync(Alice, _alicesPhone, FreeTable);
        await JoinAsync(Bob, _bobsPhone, DearTable);
        Assert.Equal((null, null), (_matches.FindMatch(Alice), _matches.FindMatch(Bob)));

        await JoinAsync(Carol, _carolsPhone, DearTable);
        _time.Advance(BotDelay);

        var (alice, bob, carol) = (await MatchAsync(Alice), await MatchAsync(Bob), await MatchAsync(Carol));
        Assert.Equal((FreeTable, DearTable), (alice.TableId, bob.TableId));
        Assert.Equal(bob.MatchId, carol.MatchId);
        Assert.Contains(new MatchSeat(IsBot: true), alice.Seats);
    }

    [Theory]
    [InlineData(ClosedTable, 500, 1100, QueueRefusalReason.TableClosed)]
    [InlineData(DearTable, 500, 1099, QueueRefusalReason.RatingTooLow)]
    [InlineData(DearTable, 499, 1100, QueueRefusalReason.NotEnoughCoins)]
    [InlineData(null, 500, 1100, QueueRefusalReason.NoRunningMatch)]
    public async Task PlayerWhoMayNotSitDown_IsRefusedAndInNoQueue(int? table, long coins, int rating, QueueRefusalReason reason)
    {
        await JoinAsync(Alice, _alicesPhone, FreeTable);
        _profiles.Profile = _profiles.Profile with { Coins = coins, Rating = rating };

        Assert.Equal(reason, await _matchmaker.JoinAsync(Alice, _alicesPhone, table, wantsTutorial: false, CancellationToken.None));

        _time.Advance(BotDelay);
        Assert.Null(_matches.FindMatch(Alice));
    }

    [Theory]
    [InlineData(DearTable, 500, 1100)]
    [InlineData(FreeTable, 0, 100)]
    public async Task PlayerWithJustEnough_IsLetIn(int table, long coins, int rating)
    {
        _profiles.Profile = _profiles.Profile with { Coins = coins, Rating = rating };

        await JoinAsync(Alice, _alicesPhone, table);
        _time.Advance(BotDelay);

        Assert.Equal(table, (await MatchAsync(Alice)).TableId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ClosedTable)]
    [InlineData(DearTable)]
    public async Task PlayerWithARunningMatch_ReturnsToItWhateverTableTheyName(int? table)
    {
        await JoinAsync(Alice, _alicesPhone, FreeTable);
        _time.Advance(BotDelay);
        var match = await MatchAsync(Alice);
        _profiles.Profile = _profiles.Profile with { Coins = 0, Rating = 0 };

        Assert.Null(await _matchmaker.JoinAsync(Alice, _alicesPhone, table, wantsTutorial: false, CancellationToken.None));

        var again = await MatchAsync(Alice);
        Assert.Equal((match.MatchId, FreeTable), (again.MatchId, again.TableId));
    }

    [Theory]
    [InlineData(FreeTable)]
    [InlineData(ClosedTable)]
    public async Task PlayerWhoLeavesDuringTheCheck_IsNeitherSeatedNorRefused(int table)
    {
        var answer = new TaskCompletionSource();
        _tables.BeforeAnswer = _ => answer.Task;
        var join = _matchmaker.JoinAsync(Alice, _alicesPhone, table, wantsTutorial: false, CancellationToken.None);

        _matchmaker.Leave(_alicesPhone);
        answer.SetResult();

        Assert.Null(await join);
        await JoinAsync(Bob, _bobsPhone, FreeTable);
        _time.Advance(BotDelay);
        Assert.Null(_matches.FindMatch(Alice));
    }

    [Theory]
    [InlineData(DearTable)]
    [InlineData(ClosedTable)]
    public async Task PlayerWhoJoinsAgainDuringTheCheck_WaitsOnlyAtTheLastTable(int firstTable)
    {
        var answer = new TaskCompletionSource();
        _tables.BeforeAnswer = table => table == firstTable ? answer.Task : Task.CompletedTask;
        var first = _matchmaker.JoinAsync(Alice, _alicesPhone, firstTable, wantsTutorial: false, CancellationToken.None);

        await JoinAsync(Alice, new object(), FreeTable);
        answer.SetResult();

        Assert.Null(await first);
        _matchmaker.Leave(_alicesPhone);
        await JoinAsync(Bob, _bobsPhone, DearTable);
        Assert.Null(_matches.FindMatch(Bob));
        _time.Advance(BotDelay);
        Assert.Equal(FreeTable, (await MatchAsync(Alice)).TableId);
    }

    [Theory]
    [InlineData(FreeTable)]
    [InlineData(ClosedTable)]
    public async Task PlayerWhoseMatchComesBackDuringTheCheck_ReturnsToIt(int table)
    {
        var answer = new TaskCompletionSource();
        _tables.BeforeAnswer = _ => answer.Task;
        var join = _matchmaker.JoinAsync(Alice, _alicesPhone, table, wantsTutorial: false, CancellationToken.None);

        _matches.Start(Table, TestProfiles.Seat(Alice, _bobsPhone));
        var match = await MatchAsync(Alice);
        answer.SetResult();

        Assert.Null(await join);
        Assert.Equal(match.MatchId, (await MatchAsync(Alice)).MatchId);
        _tables.BeforeAnswer = _ => Task.CompletedTask;
        await JoinAsync(Bob, _bobsPhone, FreeTable);
        Assert.Null(_matches.FindMatch(Bob));
    }

    [Fact]
    public async Task CheckThatFails_LeavesNobodyInTheQueue()
    {
        _tables.BeforeAnswer = _ => Task.FromException(new IOException());
        await Assert.ThrowsAsync<IOException>(() => _matchmaker.JoinAsync(Alice, _alicesPhone, FreeTable, wantsTutorial: false, CancellationToken.None));
        _tables.BeforeAnswer = _ => Task.CompletedTask;

        await JoinAsync(Bob, _bobsPhone);

        Assert.Equal((null, null), (_matches.FindMatch(Alice), _matches.FindMatch(Bob)));
    }

    private async Task JoinAsync(PlayerId player, object connection, int table = FreeTable)
    {
        Assert.Null(await _matchmaker.JoinAsync(player, connection, table, wantsTutorial: false, CancellationToken.None));
    }

    private async Task<MatchFound> MatchAsync(PlayerId player)
    {
        while (true)
        {
            var envelope = await _inboxes.NextAsync(player);
            if (envelope.Type == MessageType.MatchFound)
            {
                return ProtocolSerializer.Deserialize<MatchFound>(envelope.Payload);
            }
        }
    }
}
