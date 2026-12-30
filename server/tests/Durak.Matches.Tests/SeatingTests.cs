using Durak.Contracts;
using Durak.Matches.Tests.Support;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class SeatingTests
{
    private const string AliceHand = "6♦ 9♣ 10♠ J♥ Q♥ K♥";
    private const string BobHand = "7♦ 8♦ Q♣ K♣ Q♠ K♠";
    private const string Stock = "7♥ 8♥ A♦";

    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task NewMatch_IsDealtOnceEveryPlayerIsAtTheTable()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock);
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);
        await duel.ReceiveAsync<MatchFound>(Bob, MessageType.MatchFound);

        duel.TakeSeat(Alice);
        await AssertNothingIsDealtAsync(duel);
        duel.TakeSeat(Bob);

        var alice = await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot);
        var bob = await duel.ReceiveAsync<MatchSnapshot>(Bob, MessageType.MatchSnapshot);
        Assert.Equal(0, alice.StateVersion);
        Assert.Equal(Hand(AliceHand), alice.View.Hand);
        Assert.Equal(Hand(BobHand), bob.View.Hand);
    }

    [Fact]
    public async Task PlayersWhoNeverSit_AreDealtInWhenTheSeatingTimeIsOver()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock);
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);

        duel.Time.Advance(SeatingTime - Moment);
        await AssertNothingIsDealtAsync(duel);
        duel.Time.Advance(Moment);

        Assert.Equal(0, (await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot)).StateVersion);
    }

    [Fact]
    public async Task TurnClock_StartsAtTheDeal()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock, bots: Bob);
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);

        duel.Time.Advance(SeatingTime - Moment);
        duel.TakeSeat(Alice);

        var dealt = await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot);
        Assert.Equal([new SeatClock(0, (int)TurnTime.TotalMilliseconds, (int)TurnTime.TotalMilliseconds)], dealt.Clocks);
    }

    [Fact]
    public async Task Bot_MakesItsFirstMoveOnlyAfterTheDeal()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock, bots: Alice);
        await duel.ReceiveAsync<MatchFound>(Bob, MessageType.MatchFound);

        duel.LoseConnection(Bob);
        duel.Rejoin(Bob);
        await duel.ReceiveAsync<MatchFound>(Bob, MessageType.MatchFound);
        duel.Time.Advance(BotThinkTime);
        duel.TakeSeat(Bob);
        var dealt = await duel.ReceiveAsync<MatchSnapshot>(Bob, MessageType.MatchSnapshot);
        duel.Time.Advance(BotThinkTime);

        Assert.Equal(0, dealt.StateVersion);
        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    [Fact]
    public async Task PlayerWhoLeavesBeforeTheDeal_IsDealtInWithoutHoldingItUp()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock);
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);
        duel.TakeSeat(Alice);

        duel.Leave(Bob);

        Assert.Equal(new SeatStatusChanged(1, SeatStatus.PlayedByBot), await duel.StatusAsync(Alice));
        var dealt = await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot);
        Assert.Equal([SeatStatus.Connected, SeatStatus.PlayedByBot], dealt.Statuses);
        Assert.Equal([Alice, Bob], duel.Log.Header.Seats);
    }

    [Fact]
    public async Task PlayerWhoAsksForTheMatchAgainBeforeTheDeal_IsToldOnlyThatItIsFound()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock, bots: Bob);
        await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);

        duel.Rejoin(Alice);
        var again = await duel.ReceiveAsync<MatchFound>(Alice, MessageType.MatchFound);
        await AssertNothingIsDealtAsync(duel);
        duel.TakeSeat(Alice);

        Assert.Equal(MatchId, again.MatchId);
        Assert.Equal(0, (await duel.ReceiveAsync<MatchSnapshot>(Alice, MessageType.MatchSnapshot)).StateVersion);
    }

    // The mailbox keeps the order, so an answer to a command shows that nothing was dealt before it.
    private static async Task AssertNothingIsDealtAsync(HostedDuel duel)
    {
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));

        Assert.Equal(new CommandReply(CommandOutcome.Stale, null), await duel.ReplyAsync(Alice));
    }
}
