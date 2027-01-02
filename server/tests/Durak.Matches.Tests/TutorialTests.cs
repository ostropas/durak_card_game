using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class TutorialTests : IDisposable
{
    private const int FreeTable = 3;
    private const int DearTable = 8;

    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan BotDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan TutorialBotDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TutorialReturnTime = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan MaxBotThinkTime = TimeSpan.FromSeconds(1.5);

    private readonly object _phone = new();
    private readonly Inboxes _inboxes = new();
    private readonly StubMatchLogs _logs = new();
    private readonly StubMatchResults _results = new();
    private readonly FakeTimeProvider _time = new();
    private readonly StubProfiles _profiles = new() { IsNewcomer = true };
    private readonly MatchRegistry _matches;
    private readonly Matchmaker _matchmaker;
    private Guid _started;
    private MatchAction[] _offer = [];

    public TutorialTests()
    {
        var options = new MatchOptions { BotDelay = BotDelay, TutorialBotDelay = TutorialBotDelay, TutorialReturnTime = TutorialReturnTime, ReturnTime = ReturnTime, MaxBotThinkTime = MaxBotThinkTime };
        var tables = new StubTables(
            new TableTerms(new MatchTable(FreeTable, TurnTime), Entry: 0, MinRating: null),
            new TableTerms(new MatchTable(DearTable, TurnTime), Entry: 500, MinRating: null));
        _matches = new MatchRegistry(_inboxes, _logs, _results, _time, options, NullLogger<MatchRegistry>.Instance);
        _matchmaker = new Matchmaker(_matches, tables, _profiles, _time, options);
    }

    private MemoryMatchLog Log => _logs.Of(_started);

    public void Dispose()
    {
        _matches.Dispose();
    }

    [Fact]
    public async Task Newcomer_GetsABotAlmostAtOnce()
    {
        await JoinAsync(Alice, FreeTable, wantsTutorial: true);

        _time.Advance(TutorialBotDelay - Moment);
        Assert.Null(_matches.FindMatch(Alice));
        _time.Advance(Moment);

        var match = await NextAsync<MatchFound>(MessageType.MatchFound);
        Assert.True(match.IsTutorial);
        Assert.Equal([new MatchSeat(IsBot: false, TestProfiles.Alices), new MatchSeat(IsBot: true)], match.Seats);
        Assert.True(_matches.IsInTutorial(Alice));
    }

    [Theory]
    [InlineData(false, true, FreeTable)]
    [InlineData(true, false, FreeTable)]
    [InlineData(true, true, DearTable)]
    public async Task AnyoneElse_GetsAnOrdinarySearch(bool isNewcomer, bool wantsTutorial, int table)
    {
        _profiles.IsNewcomer = isNewcomer;

        await JoinAsync(Alice, table, wantsTutorial);
        _time.Advance(BotDelay - Moment);
        Assert.Null(_matches.FindMatch(Alice));
        _time.Advance(Moment);

        Assert.False((await NextAsync<MatchFound>(MessageType.MatchFound)).IsTutorial);
        Assert.False(_matches.IsInTutorial(Alice));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Newcomer_IsNotSeatedWithAnotherPlayer(bool newcomerComesFirst)
    {
        var (first, second) = newcomerComesFirst ? (Alice, Bob) : (Bob, Alice);

        await JoinAsync(first, FreeTable, wantsTutorial: first == Alice);
        await JoinAsync(second, FreeTable, wantsTutorial: second == Alice);

        Assert.Equal((null, null), (_matches.FindMatch(Alice), _matches.FindMatch(Bob)));
    }

    [Fact]
    public async Task FirstTwoTricks_AreGuidedAndTheRestIsFree()
    {
        var opening = await StartAsync();
        Assert.Equal([Attack("6♠")], opening.AvailableActions);

        Assert.Equal(new MatchEvent(MatchEventKind.CardDefended, 1, Card("J♠"), Card("6♠"), 0), await BotAnswersAsync(0, MessageType.Attack, new Attack(0, Card("6♠"))));
        Assert.Equal([Attack("J♦")], _offer);

        Assert.Equal(new MatchEvent(MatchEventKind.CardDefended, 1, Card("A♦"), Card("J♦"), 0), await BotAnswersAsync(2, MessageType.Attack, new Attack(2, Card("J♦"))));
        Assert.Equal([new MatchAction(MatchActionKind.Done, null, null)], _offer);

        Assert.Equal(new MatchEvent(MatchEventKind.CardAttacked, 1, Card("7♦"), null, 0), await BotAnswersAsync(4, MessageType.Done, new Done(4)));
        Assert.Equal([Defend("7♦", "Q♦")], _offer);

        Assert.Equal(new MatchEvent(MatchEventKind.CardAttacked, 1, Card("Q♣"), null, 0), await BotAnswersAsync(6, MessageType.Defend, new Defend(6, Card("7♦"), Card("Q♦"))));
        Assert.Equal([Defend("Q♣", "6♥")], _offer);

        Assert.Equal(MatchEventKind.PlayerDone, (await BotAnswersAsync(8, MessageType.Defend, new Defend(8, Card("Q♣"), Card("6♥")))).Kind);
        Assert.Equal(Hand("9♣ K♣ 7♠ Q♠ 8♥ 10♥").Select(card => new MatchAction(MatchActionKind.Attack, card, null)).ToHashSet(), [.. _offer]);
    }

    [Fact]
    public async Task CardPlayedAfterTheGuide_CannotBeTakenBack()
    {
        await StartAsync();
        await BotAnswersAsync(0, MessageType.Attack, new Attack(0, Card("6♠")));
        await BotAnswersAsync(2, MessageType.Attack, new Attack(2, Card("J♦")));
        await BotAnswersAsync(4, MessageType.Done, new Done(4));
        await BotAnswersAsync(6, MessageType.Defend, new Defend(6, Card("7♦"), Card("Q♦")));
        await BotAnswersAsync(8, MessageType.Defend, new Defend(8, Card("Q♣"), Card("6♥")));

        Send(MessageType.Attack, new Attack(10, Card("7♠")));

        await NextAsync<CommandReply>(MessageType.CommandReply);
        Assert.DoesNotContain(MatchActionKind.TakeBack, (await NextAsync<MatchUpdate>(MessageType.MatchUpdate)).AvailableActions.Select(action => action.Kind));
    }

    [Fact]
    public async Task MoveOutsideTheGuide_IsRejectedAndChangesNothing()
    {
        await StartAsync();

        Send(MessageType.Attack, new Attack(0, Card("8♥")));
        Assert.Equal(CommandOutcome.Rejected, (await NextAsync<CommandReply>(MessageType.CommandReply)).Outcome);

        Send(MessageType.Attack, new Attack(0, Card("6♠")));
        Assert.Equal(CommandOutcome.Accepted, (await NextAsync<CommandReply>(MessageType.CommandReply)).Outcome);
        var attacked = await NextAsync<MatchUpdate>(MessageType.MatchUpdate);
        Assert.Equal(1, attacked.StateVersion);
        Assert.Empty(attacked.AvailableActions);

        Send(MessageType.TakeBack, new TakeBack(1));
        Assert.Equal(CommandOutcome.Rejected, (await NextAsync<CommandReply>(MessageType.CommandReply)).Outcome);
        Assert.Empty(Log.Charges);
    }

    [Fact]
    public async Task Turn_HasNoClockAndNeverRunsOut()
    {
        Assert.Empty((await StartAsync()).Clocks);

        _time.Advance(TimeSpan.FromHours(1));
        Send(MessageType.Attack, new Attack(0, Card("6♠")));

        Assert.Equal(CommandOutcome.Accepted, (await NextAsync<CommandReply>(MessageType.CommandReply)).Outcome);
        Assert.Empty((await NextAsync<MatchUpdate>(MessageType.MatchUpdate)).Clocks);
    }

    [Fact]
    public async Task PlayerWhoComesBackInTime_GoesOnWithTheSameStep()
    {
        await StartAsync();
        await LoseConnectionAsync();
        _time.Advance(TutorialReturnTime - Moment);

        Assert.Null(await _matchmaker.JoinAsync(Alice, new object(), tableId: null, wantsTutorial: false, CancellationToken.None));
        _time.Advance(Moment);

        Assert.Equal((_started, true), await NextMatchAsync());
        Assert.Equal([Attack("6♠")], (await NextAsync<MatchSnapshot>(MessageType.MatchSnapshot)).AvailableActions);
        Assert.Equal(_started, _matches.FindMatch(Alice));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlayerWhoStaysAway_EndsTheMatchWithoutAResult(bool byLeaving)
    {
        await StartAsync();

        if (byLeaving)
        {
            _matches.Leave(new Participant(Alice, _phone));
        }
        else
        {
            await LoseConnectionAsync();
            _time.Advance(TutorialReturnTime);
        }

        await Log.Voided.WaitAsync(Inboxes.HangGuard);
        await JoinAsync(Alice, FreeTable);
        _time.Advance(BotDelay);
        Assert.NotEqual(_started, (await NextMatchAsync()).Match);
        Assert.Empty(Log.Commands);
        Assert.True(_results.IsEmpty);
    }

    [Fact]
    public async Task PlayerWhoComesBackWhileTheMatchIsGivenUp_LooksForItAnew()
    {
        await StartAsync();
        var isWriting = new TaskCompletionSource();
        var written = new TaskCompletionSource();
        Log.BeforeWrite = _ =>
        {
            isWriting.SetResult();
            return written.Task;
        };
        _matches.Leave(new Participant(Alice, _phone));
        await isWriting.Task.WaitAsync(Inboxes.HangGuard);

        await JoinAsync(Alice, table: null);
        written.SetResult();

        Assert.Equal(Alice, await _inboxes.NextDisconnectedAsync());
        Assert.Null(_matches.FindMatch(Alice));
        Assert.True(_inboxes.IsEmpty(Alice));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlayerWhoAsksForATable_LeavesTheUnfinishedTutorial(bool wantsTutorialAgain)
    {
        await StartAsync();

        await JoinAsync(Alice, FreeTable, wantsTutorialAgain);
        Assert.Null(_matches.FindMatch(Alice));
        _time.Advance(BotDelay);

        var (match, isTutorial) = await NextMatchAsync();
        Assert.NotEqual(_started, match);
        Assert.Equal(wantsTutorialAgain, isTutorial);
        Assert.Equal(match, _matches.FindMatch(Alice));
        Assert.True(Log.IsVoid);
        Assert.True(_results.IsEmpty);
    }

    [Fact]
    public async Task TutorialThatEndsBeforeItIsLeft_KeepsItsResult()
    {
        await StartAsync();
        var isWriting = new TaskCompletionSource();
        var written = new TaskCompletionSource();
        Log.BeforeWrite = _ =>
        {
            isWriting.TrySetResult();
            return written.Task;
        };
        _matches.Concede(Alice, _started);
        await isWriting.Task.WaitAsync(Inboxes.HangGuard);

        await JoinAsync(Alice, FreeTable, wantsTutorial: true);
        written.SetResult();

        Assert.Equal(new SeatResult(Alice, SeatOutcome.Lost), (await _results.NextAsync()).Seats[0]);
        Assert.False(Log.IsVoid);
    }

    [Fact]
    public async Task TutorialOfAStoppedServer_GoesOnAsATutorial()
    {
        await StartAsync();
        await BotAnswersAsync(0, MessageType.Attack, new Attack(0, Card("6♠")));
        using var restarted = new MatchRegistry(_inboxes, _logs, _results, _time, new MatchOptions(), NullLogger<MatchRegistry>.Instance);

        await restarted.RestoreAsync(Alice, CancellationToken.None);
        Assert.True(restarted.IsInTutorial(Alice));
        restarted.TryRejoin(new Participant(Alice, new object()));

        Assert.Equal((_started, true), await NextMatchAsync());
        var snapshot = await NextAsync<MatchSnapshot>(MessageType.MatchSnapshot);
        Assert.Equal([Attack("J♦")], snapshot.AvailableActions);
        Assert.Empty(snapshot.Clocks);
    }

    private static MatchAction Attack(string card)
    {
        return new MatchAction(MatchActionKind.Attack, Card(card), null);
    }

    private static MatchAction Defend(string attack, string card)
    {
        return new MatchAction(MatchActionKind.Defend, Card(card), Card(attack));
    }

    private async Task JoinAsync(PlayerId player, int? table, bool wantsTutorial = false)
    {
        Assert.Null(await _matchmaker.JoinAsync(player, _phone, table, wantsTutorial, CancellationToken.None));
    }

    private async Task<MatchSnapshot> StartAsync()
    {
        await JoinAsync(Alice, FreeTable, wantsTutorial: true);
        _time.Advance(TutorialBotDelay);
        _started = (await NextAsync<MatchFound>(MessageType.MatchFound)).MatchId;
        _matches.TakeSeat(new Participant(Alice, _phone), _started);
        return await NextAsync<MatchSnapshot>(MessageType.MatchSnapshot);
    }

    private async Task LoseConnectionAsync()
    {
        _matches.Disconnect(new Participant(Alice, _phone));

        // The answer to a command sent after it shows that the match has seen the lost connection.
        Send(MessageType.Done, new Done(StateVersion: -1));
        Assert.Equal(CommandOutcome.Stale, (await NextAsync<CommandReply>(MessageType.CommandReply)).Outcome);
    }

    private async Task<MatchEvent> BotAnswersAsync<T>(int version, MessageType type, T move)
    {
        Send(type, move);
        Assert.Equal(new CommandReply(CommandOutcome.Accepted, null), await NextAsync<CommandReply>(MessageType.CommandReply));
        Assert.Equal(version + 1, (await NextAsync<MatchUpdate>(MessageType.MatchUpdate)).StateVersion);

        _time.Advance(MaxBotThinkTime);
        var answer = await NextAsync<MatchUpdate>(MessageType.MatchUpdate);
        Assert.Equal(version + 2, answer.StateVersion);
        _offer = answer.AvailableActions;
        return answer.Events[0];
    }

    private void Send<T>(MessageType type, T message)
    {
        _matches.Execute(Alice, MatchCommand.Read(new Envelope(type, 1, ProtocolSerializer.Serialize(message))));
    }

    private async Task<(Guid? Match, bool IsTutorial)> NextMatchAsync()
    {
        var found = await NextAsync<MatchFound>(MessageType.MatchFound);
        return (found.MatchId, found.IsTutorial);
    }

    private async Task<T> NextAsync<T>(MessageType type)
    {
        var envelope = await _inboxes.NextAsync(Alice);
        Assert.Equal(type, envelope.Type);
        return ProtocolSerializer.Deserialize<T>(envelope.Payload);
    }
}
