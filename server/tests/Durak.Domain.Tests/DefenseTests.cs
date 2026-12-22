using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class DefenseTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void Defend_CoversTheAttackWithAHigherCardOfItsSuit()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var events = duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        Assert.Equal([new GameEvent.CardDefended(Duel.Bob, Cards.Card("6♥"), Cards.Card("7♥"))], events);
        Assert.Equal([new TableSlot(Cards.Card("6♥"), Cards.Card("7♥"))], duel.View(Duel.Alice).Table);
    }

    [Fact]
    public void Defend_RejectsALowerCard()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("9♥"));

        var result = duel.Execute(Duel.Bob, Command.Defend("9♥", "7♥"));

        Assert.Equal(RejectionReason.DoesNotBeat, result.Rejection);
        var view = duel.View(Duel.Bob);
        Assert.Equal([new TableSlot(Cards.Card("9♥"), null)], view.Table);
        Assert.Equal(Cards.Hand(BobHand), view.Hand);
    }

    [Fact]
    public void Defend_AcceptsATrumpAgainstAPlainCard()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("K♥"));

        duel.Accept(Duel.Bob, Command.Defend("K♥", "7♦"));

        Assert.Equal([new TableSlot(Cards.Card("K♥"), Cards.Card("7♦"))], duel.View(Duel.Alice).Table);
    }

    [Fact]
    public void Defend_AttackerCannotDefend()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var result = duel.Execute(Duel.Alice, Command.Defend("6♥", "9♥"));

        Assert.Equal(RejectionReason.NotYourTurn, result.Rejection);
    }

    [Fact]
    public void Defend_NeedsACardFromTheOwnHand()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var result = duel.Execute(Duel.Bob, Command.Defend("6♥", "9♥"));

        Assert.Equal(RejectionReason.CardNotInHand, result.Rejection);
    }

    [Fact]
    public void Defend_NeedsAnAttackingCardOnTheTable()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var result = duel.Execute(Duel.Bob, Command.Defend("10♥", "J♥"));

        Assert.Equal(RejectionReason.NoSuchAttack, result.Rejection);
    }

    [Fact]
    public void Defend_CannotCoverTheSameCardTwice()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        var result = duel.Execute(Duel.Bob, Command.Defend("6♥", "8♥"));

        Assert.Equal(RejectionReason.NoSuchAttack, result.Rejection);
    }
}
