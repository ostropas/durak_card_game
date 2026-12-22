using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class AttackTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void Attack_PutsTheAttackersCardOnTheTable()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var events = duel.Accept(Duel.Alice, Command.Attack("6♥"));

        Assert.Equal([new GameEvent.CardAttacked(Duel.Alice, Cards.Card("6♥"))], events);
        var view = duel.View(Duel.Bob);
        Assert.Equal([new TableSlot(Cards.Card("6♥"), null)], view.Table);
        Assert.Equal(new SeatView(Duel.Alice, 5), view.Seats[0]);
    }

    [Fact]
    public void Attack_DefenderCannotAttack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var result = duel.Execute(Duel.Bob, Command.Attack("7♥"));

        Assert.Equal(RejectionReason.NotYourTurn, result.Rejection);
    }

    [Fact]
    public void Attack_NeedsACardFromTheOwnHand()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var result = duel.Execute(Duel.Alice, Command.Attack("7♥"));

        Assert.Equal(RejectionReason.CardNotInHand, result.Rejection);
        Assert.Empty(duel.View(Duel.Alice).Table);
    }

    [Fact]
    public void ThrowIn_NeedsARankAlreadyOnTheTable()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var result = duel.Execute(Duel.Alice, Command.Attack("9♥"));

        Assert.Equal(RejectionReason.RankNotOnTable, result.Rejection);
    }

    [Fact]
    public void ThrowIn_AcceptsTheRankOfAnAttackingCard()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        duel.Accept(Duel.Alice, Command.Attack("6♦"));

        Assert.Equal(2, duel.View(Duel.Alice).Table.Count);
    }

    [Fact]
    public void ThrowIn_AcceptsTheRankOfADefendingCard()
    {
        var duel = Duel.Deal(alice: "6♥ 9♠ 10♥ K♥ 6♦ 10♦", bob: "9♥ 8♥ J♥ Q♥ 7♦ 8♦");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "9♥"));

        duel.Accept(Duel.Alice, Command.Attack("9♠"));

        Assert.Equal(2, duel.View(Duel.Alice).Table.Count);
    }
}
