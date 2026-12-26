using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class AbsentPlayerTests
{
    private const string AliceHand = "6♦ 9♣ 10♠ J♥ Q♥ K♥";
    private const string BobHand = "7♦ 8♦ Q♣ K♣ Q♠ K♠";
    private const string Stock = "7♥ 8♥ A♦";

    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task LostPlayer_KeepsTheSeatForTheReturnTimeThenABotPlaysIt()
    {
        var duel = await DealAsync();

        duel.LoseConnection(Alice);
        Assert.Equal(new SeatStatusChanged(0, SeatStatus.Disconnected), await duel.StatusAsync(Bob));

        duel.Time.Advance(ReturnTime - Moment);
        var held = await SnapshotAfterRejoinAsync(duel, Bob);
        Assert.Equal(0, held.StateVersion);
        Assert.Equal([SeatStatus.Disconnected, SeatStatus.Connected], held.Statuses);
        Assert.Equal([new SeatClock(0, 10_001, 30_000)], held.Clocks);

        duel.Time.Advance(Moment);
        Assert.Equal(new SeatStatusChanged(0, SeatStatus.PlayedByBot), await duel.StatusAsync(Bob));
        duel.Time.Advance(BotThinkTime);
        var move = await duel.UpdateAsync(Bob);
        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♣"), null, 0)], move.Events);
    }

    [Fact]
    public async Task PlayerWhoComesBackInTime_KeepsTheSeat()
    {
        var duel = await DealAsync();
        duel.LoseConnection(Alice);
        await duel.StatusAsync(Bob);
        duel.Time.Advance(ReturnTime / 2);

        var snapshot = await SnapshotAfterRejoinAsync(duel, Alice);
        Assert.Equal(new SeatStatusChanged(0, SeatStatus.Connected), await duel.StatusAsync(Bob));
        duel.Time.Advance(ReturnTime / 2);

        Assert.Equal([SeatStatus.Connected, SeatStatus.Connected], snapshot.Statuses);
        Assert.Equal(SeatStatus.Connected, (await SnapshotAfterRejoinAsync(duel, Bob)).Statuses[0]);
    }

    [Fact]
    public async Task EveryAbsence_HasAReturnTimeOfItsOwn()
    {
        var duel = await DealAsync();
        duel.LoseConnection(Alice);
        await duel.StatusAsync(Bob);

        // The first absence runs out while its end and the start of the second one are still in the mailbox.
        duel.Sending += (_, envelope) =>
        {
            if (envelope.Type == MessageType.CommandReply)
            {
                duel.Rejoin(Alice);
                duel.LoseConnection(Alice);
                duel.Time.Advance(ReturnTime);
            }
        };
        duel.Send(Bob, MessageType.Done, new Done(0));

        await duel.ReplyAsync(Bob);
        Assert.Equal(SeatStatus.Connected, (await duel.StatusAsync(Bob)).Status);
        Assert.Equal(SeatStatus.Disconnected, (await duel.StatusAsync(Bob)).Status);
        Assert.Equal(SeatStatus.Disconnected, (await SnapshotAfterRejoinAsync(duel, Bob)).Statuses[0]);
    }

    [Fact]
    public async Task PlayerWhoComesBackLate_TakesTheSeatFromTheBot()
    {
        var duel = await DealAsync();
        duel.LoseConnection(Alice);
        await duel.StatusAsync(Bob);
        duel.Time.Advance(ReturnTime);
        await duel.StatusAsync(Bob);
        duel.Time.Advance(BotThinkTime);
        await duel.UpdateAsync(Bob);

        var snapshot = await SnapshotAfterRejoinAsync(duel, Alice, skipped: 1);
        Assert.Equal(new SeatStatusChanged(0, SeatStatus.Connected), await duel.StatusAsync(Bob));
        duel.Send(Bob, MessageType.Defend, new Defend(1, Card("9♣"), Card("Q♣")));
        await duel.ReplyAsync(Bob);
        var defended = await duel.UpdateAsync(Bob);
        var now = await SnapshotAfterRejoinAsync(duel, Bob);

        Assert.Equal(1, snapshot.StateVersion);
        Assert.Equal([SeatStatus.Connected, SeatStatus.Connected], snapshot.Statuses);
        Assert.Equal([new SeatClock(0, 30_000, 30_000)], defended.Clocks);
        Assert.Equal(2, now.StateVersion);
    }

    [Fact]
    public async Task ReplacedConnection_ClosesWithoutMakingThePlayerAbsent()
    {
        var duel = await DealAsync();

        var replaced = duel.CurrentParticipant(Alice);
        duel.Rejoin(Alice);

        duel.Disconnect(replaced);

        Assert.Equal([SeatStatus.Connected, SeatStatus.Connected], (await SnapshotAfterRejoinAsync(duel, Bob)).Statuses);
    }

    [Fact]
    public async Task PlayerWhoLeaves_IsReplacedByABotAtOnce()
    {
        var duel = await DealAsync();

        duel.Leave(Alice);
        duel.LoseConnection(Alice);

        Assert.Equal(new SeatStatusChanged(0, SeatStatus.PlayedByBot), await duel.StatusAsync(Bob));
        duel.Time.Advance(BotThinkTime - Moment);
        Assert.Equal(0, (await SnapshotAfterRejoinAsync(duel, Bob)).StateVersion);
        duel.Time.Advance(Moment);
        var move = await duel.UpdateAsync(Bob);
        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♣"), null, 0)], move.Events);
        Assert.Equal([new SeatClock(1, 30_000, 30_000)], move.Clocks);
        Assert.Equal([SeatStatus.PlayedByBot, SeatStatus.Connected], (await SnapshotAfterRejoinAsync(duel, Bob)).Statuses);
    }

    [Fact]
    public async Task PlayerWhoReturnsBeforeTheBotMoves_MovesThemselves()
    {
        var duel = await DealAsync();
        duel.Sending += (_, envelope) =>
        {
            if (envelope.Type == MessageType.SeatStatusChanged
                && ProtocolSerializer.Deserialize<SeatStatusChanged>(envelope.Payload).Status == SeatStatus.PlayedByBot)
            {
                duel.Rejoin(Alice);
                duel.Time.Advance(BotThinkTime);
            }
        };

        duel.Leave(Alice);

        await duel.StatusAsync(Bob);
        Assert.Equal(SeatStatus.Connected, (await duel.StatusAsync(Bob)).Status);
        Assert.Equal(0, (await SnapshotAfterRejoinAsync(duel, Bob)).StateVersion);
    }

    [Fact]
    public async Task OpponentWhoseConnectionBlinks_DoesNotHoldTheBotBack()
    {
        var duel = await DealAsync();
        duel.Leave(Alice);
        await duel.StatusAsync(Bob);

        duel.Time.Advance(BotThinkTime - Moment);
        duel.LoseConnection(Bob);
        Assert.Equal(0, (await SnapshotAfterRejoinAsync(duel, Bob)).StateVersion);
        duel.Time.Advance(Moment);

        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    [Fact]
    public async Task PlayerWhoReturnsAndLeavesAgain_LeavesABotThatThinksAnew()
    {
        var duel = await DealAsync();
        duel.Leave(Alice);
        await duel.StatusAsync(Bob);
        duel.Time.Advance(BotThinkTime - Moment);

        duel.Rejoin(Alice);
        duel.Leave(Alice);
        await duel.StatusAsync(Bob);
        await duel.StatusAsync(Bob);
        duel.Time.Advance(BotThinkTime - Moment);
        Assert.Equal(0, (await SnapshotAfterRejoinAsync(duel, Bob)).StateVersion);
        duel.Time.Advance(Moment);

        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    [Fact]
    public async Task MatchWithNobodyAtTheTable_GoesOnByTheTurnTimer()
    {
        var duel = Deal(AliceHand, BobHand, Stock, bots: Bob);
        await duel.SnapshotAsync(Alice);

        duel.Leave(Alice);
        duel.Send(Alice, MessageType.Done, new Done(0));
        await duel.ReplyAsync(Alice);
        duel.Time.Advance(TurnTime - Moment);
        var waiting = await SnapshotAfterRejoinAsync(duel, Alice);
        duel.Leave(Alice);
        duel.Time.Advance(Moment);

        Assert.Equal(0, waiting.StateVersion);
        Assert.Equal([SeatStatus.Connected, SeatStatus.PlayedByBot], waiting.Statuses);
        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♣"), null, 0)], (await duel.UpdateAsync(Alice)).Events);
    }

    [Fact]
    public async Task FirstPlayerBackAtAnEmptyTable_DoesNotWaitForTheOther()
    {
        var duel = await DealAsync();
        duel.Leave(Bob);
        duel.Leave(Alice);

        var snapshot = await SnapshotAfterRejoinAsync(duel, Bob, skipped: 1);

        Assert.Equal(0, snapshot.StateVersion);
        Assert.Equal([SeatStatus.PlayedByBot, SeatStatus.Connected], snapshot.Statuses);
        Assert.Empty(snapshot.Clocks);
        duel.Time.Advance(BotThinkTime);
        Assert.Equal(1, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    private static async Task<HostedDuel> DealAsync()
    {
        var duel = Deal(AliceHand, BobHand, Stock);
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        return duel;
    }

    private static async Task<MatchSnapshot> SnapshotAfterRejoinAsync(HostedDuel duel, PlayerId player, int skipped = 0)
    {
        duel.Rejoin(player);
        for (var i = 0; i < skipped; i++)
        {
            await duel.NextAsync(player);
        }

        return await duel.SnapshotAsync(player);
    }
}
