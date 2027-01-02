using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using FsCheck;
using FsCheck.Xunit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchRecoveryTests : IDisposable
{
    private const int OpenTable = 3;

    private static readonly Dictionary<PlayerId, PublicProfile> NoProfiles = [];

    private readonly Inboxes _inboxes = new();
    private readonly StubMatchLogs _logs = new();
    private readonly StubMatchResults _results = new();
    private readonly FakeTimeProvider _time = new();
    private readonly StubTables _tables = new(new TableTerms(new MatchTable(OpenTable, TurnTime), Entry: 0, MinRating: null));
    private readonly MatchRegistry _matches;

    public MatchRecoveryTests()
    {
        _matches = new MatchRegistry(_inboxes, _logs, _results, _time, Options, NullLogger<MatchRegistry>.Instance);
    }

    public void Dispose()
    {
        _matches.Dispose();
    }

    [Property]
    public void ReplayedMatch_IsTheOneThatWasInterrupted(int seed, NonNegativeInt moves)
    {
        var (header, game, log) = Play(seed, moves.Get);

        var replayed = new StoredMatch(header, DurakGame.RulesVersion, log.Count, log, NoProfiles, IsSuperseded: false).Replay();

        Assert.NotNull(replayed);
        foreach (var player in game.Seats)
        {
            Assert.Equivalent(game.GetViewFor(player), replayed.GetViewFor(player), strict: true);
            Assert.Equal(game.GetAvailableActions(player), replayed.GetAvailableActions(player));
        }
    }

    [Fact]
    public async Task InterruptedMatch_WaitsForItsPlayersWithFreshTime()
    {
        var (log, game) = await StoreAsync(moves: 3);

        await _matches.RestoreAsync(Alice, CancellationToken.None);
        _time.Advance(ReturnTime / 2);
        _matches.TryRejoin(new Participant(Alice, _inboxes));
        var found = await NextAsync<MatchFound>(Alice, MessageType.MatchFound);
        var snapshot = await SnapshotAsync(Alice);

        Assert.Equal(Table.Id, found.TableId);
        Assert.Equal([TestProfiles.Alices, TestProfiles.Bobs], found.Seats.Select(seat => seat.Player));
        Assert.Equal([4], log.Takeovers);
        Assert.Equal((MatchId, MatchId), (_matches.FindMatch(Alice), _matches.FindMatch(Bob)));
        Assert.Equal(4, snapshot.StateVersion);
        Assert.Equal(game.GetViewFor(Alice).Hand.Select(card => Card(card)), snapshot.View.Hand);
        Assert.Equal([SeatStatus.Connected, SeatStatus.Disconnected], snapshot.Statuses);
        Assert.Equal((TurnTime - (ReturnTime / 2)).TotalMilliseconds, Assert.Single(snapshot.Clocks).RemainingMilliseconds);

        _time.Advance(ReturnTime / 2);

        Assert.Equal(new SeatStatusChanged(1, SeatStatus.PlayedByBot), await NextAsync<SeatStatusChanged>(Alice, MessageType.SeatStatusChanged));
    }

    [Fact]
    public async Task RestoredMatch_IsPlayedOnAndRecorded()
    {
        var (log, _) = await StoreAsync(moves: 3);
        await _matches.RestoreAsync(Bob, CancellationToken.None);

        _matches.Concede(Bob, MatchId);

        var result = await _results.NextAsync();
        Assert.Equal([new SeatResult(Alice, SeatOutcome.Won), new SeatResult(Bob, SeatOutcome.Lost)], result.Seats);
        Assert.Equal((5, 1, new GameCommand.Concede()), log.Commands[^1]);
    }

    [Fact]
    public async Task PlayersReturningAtTheSameTime_ShareOneMatch()
    {
        var (log, _) = await StoreAsync(moves: 3);
        var answer = new TaskCompletionSource();
        log.AfterTakeover = () => answer.Task;

        var alice = _matches.RestoreAsync(Alice, CancellationToken.None);
        var bob = _matches.RestoreAsync(Bob, CancellationToken.None);
        answer.SetResult();
        await Task.WhenAll(alice, bob).WaitAsync(Inboxes.HangGuard);

        Assert.Equal([4], log.Takeovers);
        Assert.Equal((MatchId, MatchId), (_matches.FindMatch(Alice), _matches.FindMatch(Bob)));
    }

    [Fact]
    public async Task MoveOfAnotherProcessDuringTheTakeover_IsNotLost()
    {
        var (log, game) = await StoreAsync(moves: 3);
        var player = game.Seats.First(seat => game.GetAvailableActions(seat).Count > 0);
        var move = game.GetAvailableActions(player)[0];
        log.BeforeWrite = _ =>
        {
            log.BeforeWrite = _ => Task.CompletedTask;
            return log.AppendAsync(MatchId, 4, game.Seats.ToList().IndexOf(player), move, CancellationToken.None);
        };

        await _matches.RestoreAsync(Alice, CancellationToken.None);
        _matches.TryRejoin(new Participant(Alice, _inboxes));

        game.Execute(player, move);
        var snapshot = await SnapshotAsync(Alice);
        Assert.Equal([5], log.Takeovers);
        Assert.Equal(5, snapshot.StateVersion);
        Assert.Equal(game.GetViewFor(Alice).Hand.Select(card => Card(card)), snapshot.View.Hand);
        Assert.Equal(game.GetViewFor(Alice).Table.Count, snapshot.View.Table.Length);
    }

    [Fact]
    public async Task MatchFinishedInItsLog_IsOnlyRecorded()
    {
        var (log, _) = await StoreAsync(moves: 3);
        _matches.Start(Table, TestProfiles.Seat(Alice, _inboxes));
        await log.AppendAsync(MatchId, 4, 0, new GameCommand.Concede(), CancellationToken.None);

        await _matches.RestoreAsync(Bob, CancellationToken.None);

        var result = await _results.NextAsync();
        Assert.Equal(MatchId, result.MatchId);
        Assert.Equal([new SeatResult(Alice, SeatOutcome.Lost), new SeatResult(Bob, SeatOutcome.Won)], result.Seats);
        Assert.Null(_matches.FindMatch(Bob));
        Assert.Empty(log.Takeovers);
        Assert.False(log.IsVoid);
    }

    [Fact]
    public void MatchOfOtherRules_DoesNotReplay()
    {
        var (header, _, log) = Play(number: 1, moves: 3);

        Assert.NotNull(new StoredMatch(header, DurakGame.RulesVersion, 3, log, NoProfiles, IsSuperseded: false).Replay());
        Assert.Null(new StoredMatch(header, DurakGame.RulesVersion + 1, 3, log, NoProfiles, IsSuperseded: false).Replay());
    }

    [Theory]
    [MemberData(nameof(ImpossibleMoves))]
    public void MoveTheRulesDoNotKnow_StopsTheReplay(int seat, GameCommand? command)
    {
        var (header, _, log) = Play(number: 1, moves: 3);

        Assert.Null(new StoredMatch(header, DurakGame.RulesVersion, 4, [.. log, new StoredMove(seat, command)], NoProfiles, IsSuperseded: false).Replay());
    }

    public static TheoryData<int, GameCommand?> ImpossibleMoves()
    {
        var card = new Domain.Card(Domain.Rank.Ace, Domain.Suit.Spades);
        return new TheoryData<int, GameCommand?>
        {
            { 0, new GameCommand.Defend(card, card) },
            { 0, null },
            { 2, new GameCommand.Concede() },
        };
    }

    [Theory]
    [InlineData(DurakGame.RulesVersion + 1, false)]
    [InlineData(DurakGame.RulesVersion, true)]
    public async Task MatchThatCannotGoOn_IsVoid(int rulesVersion, bool isSuperseded)
    {
        var (log, _) = await StoreAsync(moves: 3);
        log.RulesVersion = rulesVersion;
        log.IsSuperseded = isSuperseded;

        await _matches.RestoreAsync(Alice, CancellationToken.None);

        Assert.True(log.IsVoid);
        Assert.Null(_matches.FindMatch(Alice));
        Assert.True(_results.IsEmpty);
    }

    [Fact]
    public async Task VoidMatch_TellsItsPlayersWhatCameBack()
    {
        var (log, _) = await StoreAsync(moves: 3);
        log.RulesVersion = DurakGame.RulesVersion + 1;
        log.Refunded =
        [
            new ChangedProfile(Alice, new PlayerProfile("Alice", 1100, 990, 4, AvatarId.Dancer, 340, LookId.FrostBack, LookId.NavyFelt)),
            new ChangedProfile(Bob, new PlayerProfile("Bob", 700, 1010, 9, AvatarId.Captain, 20, LookId.OnyxBack, LookId.MossFelt)),
        ];

        await _matches.RestoreAsync(Alice, CancellationToken.None);

        Assert.Equal(new ProfileChanged("Alice", 1100, 990, 4, AvatarId.Dancer, 340, LookId.FrostBack, LookId.NavyFelt), await NextAsync<ProfileChanged>(Alice, MessageType.ProfileChanged));
        Assert.Equal(new ProfileChanged("Bob", 700, 1010, 9, AvatarId.Captain, 20, LookId.OnyxBack, LookId.MossFelt), await NextAsync<ProfileChanged>(Bob, MessageType.ProfileChanged));
    }

    [Fact]
    public async Task PlayerInAnotherMatch_StaysInItAndTheOldOneIsVoid()
    {
        var (log, _) = await StoreAsync(moves: 3);
        _matches.Start(Table, TestProfiles.Seat(Alice, _inboxes));
        var running = _matches.FindMatch(Alice);

        await _matches.RestoreAsync(Alice, CancellationToken.None);
        await _matches.RestoreAsync(Bob, CancellationToken.None);

        Assert.NotNull(running);
        Assert.Equal((running, null), (_matches.FindMatch(Alice), _matches.FindMatch(Bob)));
        Assert.True(log.IsVoid);
    }

    [Fact]
    public async Task PlayerWhoStartsAnotherMatchDuringTheTakeover_StaysInIt()
    {
        var (log, _) = await StoreAsync(moves: 3);
        log.AfterTakeover = () =>
        {
            log.AfterTakeover = () => Task.CompletedTask;
            _matches.Start(Table, TestProfiles.Seat(Alice, _inboxes));
            return Task.CompletedTask;
        };

        await _matches.RestoreAsync(Bob, CancellationToken.None);

        Assert.NotNull(_matches.FindMatch(Alice));
        Assert.NotEqual(MatchId, _matches.FindMatch(Alice));
        Assert.Null(_matches.FindMatch(Bob));
        Assert.True(log.IsVoid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DatabaseThatNeverAnswersOnePlayer_DoesNotHoldUpTheNext(bool isSuperseded)
    {
        var (log, _) = await StoreAsync(moves: 3);
        log.IsSuperseded = isSuperseded;
        var isWaiting = new TaskCompletionSource();
        var isSent = new TaskCompletionSource();
        using var hasGivenUp = new ManualResetEventSlim();
        log.BeforeWrite = async token =>
        {
            await isWaiting.Task;
            token.Register(hasGivenUp.Wait);
            isSent.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None);
        };
        using var signIn = new CancellationTokenSource();
        var alice = _matches.RestoreAsync(Alice, signIn.Token);
        log.BeforeWrite = _ => Task.CompletedTask;
        log.IsSuperseded = false;
        isWaiting.SetResult();
        await isSent.Task;

        var cancellation = signIn.CancelAsync();
        try
        {
            await _matches.RestoreAsync(Bob, CancellationToken.None).WaitAsync(Inboxes.HangGuard);
        }
        finally
        {
            hasGivenUp.Set();
            await cancellation;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => alice);
        Assert.Equal(MatchId, _matches.FindMatch(Bob));
    }

    [Fact]
    public async Task SearchingPlayerWhoseMatchIsRestored_ReturnsToItInsteadOfABot()
    {
        await StoreAsync(moves: 3);
        var matchmaker = new Matchmaker(_matches, _tables, new StubProfiles(), _time, Options);
        await matchmaker.JoinAsync(Alice, _inboxes, OpenTable, wantsTutorial: false, CancellationToken.None);

        await _matches.RestoreAsync(Bob, CancellationToken.None);
        _time.Advance(Options.BotDelay);

        Assert.Equal(MatchId, (await NextAsync<MatchFound>(Alice, MessageType.MatchFound)).MatchId);
        Assert.Equal(MatchId, _matches.FindMatch(Alice));
    }

    [Fact]
    public async Task SearchingPlayerWhoseMatchIsRestored_IsNotGivenANewOpponent()
    {
        var carol = new PlayerId(new Guid(3, 0, 0, new byte[8]));
        await StoreAsync(moves: 3);
        var matchmaker = new Matchmaker(_matches, _tables, new StubProfiles(), _time, Options);
        await matchmaker.JoinAsync(Alice, _inboxes, OpenTable, wantsTutorial: false, CancellationToken.None);

        await _matches.RestoreAsync(Bob, CancellationToken.None);
        await matchmaker.JoinAsync(carol, _inboxes, OpenTable, wantsTutorial: false, CancellationToken.None);

        Assert.Equal(MatchId, (await NextAsync<MatchFound>(Alice, MessageType.MatchFound)).MatchId);
        Assert.Null(_matches.FindMatch(carol));
        _time.Advance(Options.BotDelay);
        Assert.NotNull(_matches.FindMatch(carol));
    }

    private static Contracts.Card Card(Domain.Card card)
    {
        return new Contracts.Card(Enum.Parse<Contracts.Rank>(card.Rank.ToString()), Enum.Parse<Contracts.Suit>(card.Suit.ToString()));
    }

    private static (MatchHeader Header, DurakGame Game, List<StoredMove> Log) Play(int number, int moves)
    {
        var seed = new byte[SeededRandomSource.SeedLength];
        BitConverter.TryWriteBytes(seed, number);
        var choices = new Random(number);
        var game = DurakGame.Create([Alice, Bob], new SeededRandomSource(seed));
        List<StoredMove> log = [];
        while (log.Count < moves && NextMoves(game) is { Count: > 0 } next)
        {
            var move = next[choices.Next(next.Count)];
            game.Execute(game.Seats[move.Seat], move.Command!);
            log.Add(move);
        }

        return (new MatchHeader(MatchId, seed, DateTimeOffset.UnixEpoch, [Alice, Bob], Table), game, log);
    }

    private static List<StoredMove> NextMoves(DurakGame game)
    {
        return [.. game.Seats.SelectMany((player, seat) => game.GetAvailableActions(player).Select(command => new StoredMove(seat, command)))];
    }

    private async Task<(MemoryMatchLog Log, DurakGame Game)> StoreAsync(int moves)
    {
        var (header, game, played) = Play(number: 1, moves);
        await _logs.OpenAsync(header, CancellationToken.None);
        for (var index = 0; index < played.Count; index++)
        {
            await _logs.AppendAsync(MatchId, index + 1, played[index].Seat, played[index].Command!, CancellationToken.None);
        }

        return (_logs.Of(MatchId), game);
    }

    private Task<MatchSnapshot> SnapshotAsync(PlayerId player)
    {
        return NextAsync<MatchSnapshot>(player, MessageType.MatchSnapshot);
    }

    private async Task<T> NextAsync<T>(PlayerId player, MessageType type)
    {
        Envelope envelope;
        do
        {
            envelope = await _inboxes.NextAsync(player);
        }
        while (envelope.Type != type);

        return ProtocolSerializer.Deserialize<T>(envelope.Payload);
    }
}
