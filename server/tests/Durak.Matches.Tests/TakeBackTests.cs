using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class TakeBackTests
{
    private const string AliceHand = "6♦ 9♣ 10♣ 9♠ 10♠ K♥";
    private const string BobHand = "7♦ 8♦ Q♣ K♣ Q♠ K♠";
    private const string Stock = "7♥ 8♥ A♦";

    private static readonly MatchAction Offer = new(MatchActionKind.TakeBack, null, null, MatchHost.TakeBackPrice);

    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task PlayedCard_IsOfferedBackToItsPlayerAlone()
    {
        var duel = Deal(AliceHand, BobHand, Stock);

        var (alice, bob) = await AttackAsync(duel);

        Assert.Contains(Offer, alice.AvailableActions);
        Assert.DoesNotContain(bob.AvailableActions, action => action.Kind == MatchActionKind.TakeBack);
    }

    [Fact]
    public async Task TakeBack_ChargesThePlayerAndReturnsTheCard()
    {
        var duel = Deal(AliceHand, BobHand, Stock);
        duel.Log.Payer = new PlayerProfile("Alice", 1040, 1016, 7, AvatarId.Dancer, 340, LookId.FrostBack, LookId.NavyFelt);
        await AttackAsync(duel);

        duel.Send(Alice, MessageType.TakeBack, new TakeBack(1));

        Assert.Equal(new CommandReply(CommandOutcome.Accepted, null), await duel.ReplyAsync(Alice));
        Assert.Equal(
            new ProfileChanged("Alice", 1040 - MatchHost.TakeBackPrice, 1016, 8, AvatarId.Dancer, 340, LookId.FrostBack, LookId.NavyFelt),
            await duel.ReceiveAsync<ProfileChanged>(Alice, MessageType.ProfileChanged));
        var (alice, bob) = (await duel.UpdateAsync(Alice), await duel.UpdateAsync(Bob));
        Assert.All([alice, bob], update =>
        {
            Assert.Equal(2, update.StateVersion);
            Assert.Equal([new MatchEvent(MatchEventKind.CardTakenBack, 0, Card("9♣"), null, 0)], update.Events);
            Assert.Empty(update.View.Table);
        });
        Assert.Equal(Hand(AliceHand), alice.View.Hand);
        Assert.Equal([(2, Alice, MatchHost.TakeBackPrice)], duel.Log.Charges);
        Assert.Equal((2, 0, new GameCommand.TakeBack()), duel.Log.Commands[^1]);
    }

    [Fact]
    public async Task PlayerWhoCannotPay_KeepsTheCardOnTheTable()
    {
        var duel = Deal(AliceHand, BobHand, Stock);
        duel.Log.Payer = new PlayerProfile("Alice", MatchHost.TakeBackPrice - 1, 1000, 7, AvatarId.Dancer, Crystals: 0, LookId.EmeraldBack, LookId.GreenFelt);
        await AttackAsync(duel);

        duel.Send(Alice, MessageType.TakeBack, new TakeBack(1));
        duel.Send(Bob, MessageType.Defend, new Defend(1, Card("9♣"), Card("Q♣")));

        Assert.Equal(new CommandReply(CommandOutcome.Rejected, Contracts.RejectionReason.TakeBackUnavailable), await duel.ReplyAsync(Alice));
        Assert.Equal(CommandOutcome.Accepted, (await duel.ReplyAsync(Bob)).Outcome);
        Assert.Equal([new Contracts.TableSlot(Card("9♣"), Card("Q♣"))], (await duel.UpdateAsync(Alice)).View.Table);
        Assert.Equal([1, 2], duel.Log.Commands.Select(row => row.Seq));
    }

    [Theory]
    [InlineData(1, CommandOutcome.Stale)]
    [InlineData(2, CommandOutcome.Rejected)]
    public async Task OpponentWhoWasFirst_LeavesNothingToPayFor(int stateVersion, CommandOutcome outcome)
    {
        var duel = Deal(AliceHand, BobHand, Stock);
        await AttackAsync(duel);
        duel.Send(Bob, MessageType.Defend, new Defend(1, Card("9♣"), Card("Q♣")));
        await duel.UpdateAsync(Alice);

        duel.Send(Alice, MessageType.TakeBack, new TakeBack(stateVersion));

        Assert.Equal(outcome, (await duel.ReplyAsync(Alice)).Outcome);
        Assert.Empty(duel.Log.Charges);
    }

    [Fact]
    public async Task Bot_WaitsWhileTheCardCanBeTakenBack()
    {
        var duel = Deal(AliceHand, BobHand, Stock, bots: Bob);
        await duel.SnapshotAsync(Alice);
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.ReplyAsync(Alice);
        await duel.UpdateAsync(Alice);

        duel.Time.Advance(TakeBackTime - Moment);
        duel.Send(Alice, MessageType.TakeBack, new TakeBack(1));
        await duel.ReplyAsync(Alice);
        await duel.ReceiveAsync<ProfileChanged>(Alice, MessageType.ProfileChanged);
        Assert.Equal(MatchEventKind.CardTakenBack, Assert.Single((await duel.UpdateAsync(Alice)).Events).Kind);

        duel.Time.Advance(TakeBackTime);
        duel.Rejoin(Alice);
        Assert.Equal(2, (await duel.SnapshotAsync(Alice)).StateVersion);
    }

    [Fact]
    public async Task BotOfAnAbsentPlayer_DoesNotWaitForItsOwnCard()
    {
        var duel = Deal(AliceHand, BobHand, Stock);
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        duel.Leave(Alice);
        await duel.StatusAsync(Bob);
        duel.Time.Advance(BotThinkTime);
        await duel.UpdateAsync(Bob);
        duel.Send(Bob, MessageType.Take, new Take(1));
        await duel.ReplyAsync(Bob);
        await duel.UpdateAsync(Bob);
        duel.Time.Advance(BotThinkTime);
        Assert.Equal([new MatchEvent(MatchEventKind.CardAttacked, 0, Card("9♠"), null, 0)], (await duel.UpdateAsync(Bob)).Events);

        duel.Time.Advance(BotThinkTime);

        Assert.Equal(4, (await duel.UpdateAsync(Bob)).StateVersion);
    }

    private static async Task<(MatchUpdate Alice, MatchUpdate Bob)> AttackAsync(HostedDuel duel)
    {
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        duel.Send(Alice, MessageType.Attack, new Attack(0, Card("9♣")));
        await duel.ReplyAsync(Alice);
        return (await duel.UpdateAsync(Alice), await duel.UpdateAsync(Bob));
    }
}
