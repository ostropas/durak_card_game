using Durak.Contracts;
using Durak.Domain;
using Durak.Domain.Tests.Support;
using Durak.Matches.Tests.Support;
using FsCheck.Xunit;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchLogTests
{
    private const string AliceHand = "6♦ 9♣ 10♣ 9♠ 10♠ K♥";
    private const string BobHand = "7♦ 8♦ Q♣ K♣ Q♠ K♠";

    [Fact]
    public async Task Deal_WritesTheHeader()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, stock: "7♥ 8♥ A♦", bots: Bob);
        duel.Time.Advance(TimeSpan.FromSeconds(2));

        duel.TakeSeat(Alice);
        await duel.SnapshotAsync(Alice);

        var header = duel.Log.Header;
        Assert.Equal((MatchId, duel.Time.GetUtcNow()), (header.MatchId, header.StartedAt));
        Assert.Equal(Seed, header.Seed);
        Assert.Equal([Alice, null], header.Seats);
        Assert.Equal(Table, header.Table);
        Assert.Empty(duel.Log.Commands);
    }

    [Fact]
    public async Task Deal_IsShownOnlyOnceTheHeaderIsInTheLog()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, stock: "7♥ 8♥ A♦", bots: Bob);
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);
        var asked = new TaskCompletionSource();
        var written = new TaskCompletionSource();
        duel.Log.BeforeWrite = _ =>
        {
            asked.SetResult();
            return written.Task;
        };

        duel.TakeSeat(Alice);
        await asked.Task.WaitAsync(Inboxes.HangGuard);

        Assert.True(duel.HasNoMessages(Alice));

        written.SetResult();

        await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot);
    }

    [Fact]
    public async Task EntryChargedAtTheDeal_IsShownToThePlayerWhoPaidIt()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, stock: "7♥ 8♥ A♦");
        duel.Log.ChargedAtTheDeal = [new ChangedProfile(Alice, new PlayerProfile("Alice", 860, 1016, 7, AvatarId.Dancer, 340, LookId.FrostBack, LookId.NavyFelt))];
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);
        await duel.ReceiveAsync<MatchFound>(Bob, MessageType.MatchFound);

        duel.TakeSeat(Alice);
        duel.TakeSeat(Bob);

        Assert.Equal(new ProfileChanged("Alice", 860, 1016, 7, AvatarId.Dancer, 340, LookId.FrostBack, LookId.NavyFelt), await duel.ReceiveAsync<ProfileChanged>(Alice, MessageType.ProfileChanged));
        await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot);
        await duel.ReceiveAsync<MatchSnapshot>(Bob, MessageType.MatchSnapshot);
    }

    [Fact]
    public async Task Move_IsShownOnlyOnceItIsInTheLog()
    {
        var duel = await DealAndSkipSnapshotsAsync();
        var asked = new TaskCompletionSource();
        var written = new TaskCompletionSource();
        duel.Log.BeforeWrite = _ =>
        {
            asked.SetResult();
            return written.Task;
        };

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await asked.Task.WaitAsync(Inboxes.HangGuard);

        Assert.True(duel.HasNoMessages(Alice));
        Assert.True(duel.HasNoMessages(Bob));

        written.SetResult();

        Assert.Equal(CommandOutcome.Accepted, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
        Assert.Equal([(1, 0, new GameCommand.Attack(Cards.Card("9♣")))], duel.Log.Commands);
    }

    [Fact]
    public async Task StaleAndRejectedCommands_AreNotLogged()
    {
        var duel = await DealAndSkipSnapshotsAsync();

        duel.Send(Alice, MessageType.Attack, new Attack(7, Card("9♣")));
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("Q♣")));

        Assert.Equal(CommandOutcome.Stale, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Equal(CommandOutcome.Rejected, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Empty(duel.Log.Commands);
    }

    [Fact]
    public async Task MoveOfAnIdlePlayer_IsLoggedForTheirSeat()
    {
        var duel = await DealAndSkipSnapshotsAsync();

        duel.Time.Advance(TurnTime);
        await duel.UpdateAsync(Alice);

        var (seq, seat, command) = Assert.Single(duel.Log.Commands);
        Assert.Equal((1, 0), (seq, seat));
        Assert.IsType<GameCommand.Attack>(command);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MoveThatDoesNotReachTheLogInTime_EndsTheMatchUnseen(bool hangs)
    {
        var duel = await DealAndSkipSnapshotsAsync();
        var asked = new TaskCompletionSource<CancellationToken>();
        duel.Log.BeforeWrite = async limit =>
        {
            asked.SetResult(limit);
            await (hangs ? Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None) : Task.FromException(new IOException()));
        };

        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        var limit = await asked.Task.WaitAsync(Inboxes.HangGuard);
        while (hangs && !duel.Completion.IsCompleted)
        {
            // The write is asked for a moment before the match starts to count its time.
            duel.Time.Advance(LogTimeout);
            await Task.Delay(1);
        }

        var failure = await Record.ExceptionAsync(() => duel.Completion);
        Assert.Equal(hangs ? typeof(TimeoutException) : typeof(IOException), failure?.GetType());
        Assert.Equal(hangs, limit.IsCancellationRequested);
        Assert.False(duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣"))), "the match is over, not just the wait of the test");
        Assert.True(duel.HasNoMessages(Alice));
        Assert.True(duel.HasNoMessages(Bob));
    }

    [Property]
    public async Task ReplayedLog_IsTheSameGame(int seed)
    {
        var duel = Shuffle(seed);
        var ends = await Task.WhenAll(
            Task.Run(new RandomClient(() => duel.NextAsync(Alice), envelope => duel.Send(Alice, envelope), seed).PlayAsync),
            Task.Run(new RandomClient(() => duel.NextAsync(Bob), envelope => duel.Send(Bob, envelope), ~seed).PlayAsync));
        await duel.Completion;

        var game = DurakGame.Create([Alice, Bob], new TestRandomSource(seed));
        Assert.Equal(Enumerable.Range(1, duel.Log.Commands.Count), duel.Log.Commands.Select(row => row.Seq));
        Assert.All(duel.Log.Commands, row => Assert.True(game.Execute(game.Seats[row.Seat], row.Command).IsAccepted));

        var view = game.GetViewFor(Alice);
        var end = ends[0].End;
        Assert.Equal(GamePhase.Finished, view.Phase);
        Assert.Equal(end.CardCounts, view.Seats.Select(seat => seat.CardCount));
        Assert.Equal(end.Hand.Select(card => ((int)card.Rank, (int)card.Suit)), view.Hand.Select(card => ((int)card.Rank, (int)card.Suit)));
        Assert.Equal(end.Loser, view.Loser is { } loser ? game.Seats.ToList().IndexOf(loser) : null);
    }

    private static async Task<HostedDuel> DealAndSkipSnapshotsAsync()
    {
        var duel = Deal(AliceHand, BobHand, stock: "7♥ 8♥ A♦");
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        return duel;
    }
}
