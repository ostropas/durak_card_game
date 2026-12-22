using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class AttackLimitTests
{
    [Fact]
    public void FirstTrick_StopsAtFiveAttackingCards()
    {
        var duel = DealFiveAttackingCards();

        var result = duel.Execute(Duel.Alice, Command.Attack("7♣"));

        Assert.Equal(RejectionReason.AttackLimitReached, result.Rejection);
    }

    [Fact]
    public void Limit_ClosesABeatenTrickWithoutWaitingForTheAttacker()
    {
        var duel = DealFiveAttackingCards();
        duel.Accept(Duel.Bob, Command.Defend("6♠", "8♦"));
        duel.Accept(Duel.Bob, Command.Defend("6♦", "9♦"));
        duel.Accept(Duel.Bob, Command.Defend("7♥", "10♦"));

        var events = duel.Accept(Duel.Bob, Command.Defend("7♠", "J♦"));

        Assert.Equal(
            [
                new GameEvent.CardDefended(Duel.Bob, Cards.Card("7♠"), Cards.Card("J♦")),
                new GameEvent.TrickBeaten(10),
                new GameEvent.TurnChanged(Duel.Bob, Duel.Alice),
            ],
            events);
        Assert.Equal([Cards.Card("7♣")], duel.View(Duel.Alice).Hand);
    }

    [Fact]
    public void Limit_HandsOverATakenTrickWithoutWaitingForTheAttacker()
    {
        var duel = DealFiveAttackingCards();

        var events = duel.Accept(Duel.Bob, Command.Take);

        Assert.Equal(
            [
                new GameEvent.TakeDeclared(Duel.Bob),
                new GameEvent.CardsTaken(Duel.Bob, 6),
                new GameEvent.TurnChanged(Duel.Alice, Duel.Bob),
            ],
            events);
        Assert.Equal([Cards.Card("7♣")], duel.View(Duel.Alice).Hand);
    }

    [Fact]
    public void LaterTrick_AllowsSixAttackingCards()
    {
        var duel = Duel.Deal(alice: "9♥ 6♦ 6♥ 6♠ 7♥ 7♠", bob: "7♦ 8♦ 9♦ 10♦ J♦ Q♦", stock: "7♣ K♦");
        duel.Accept(Duel.Alice, Command.Attack("9♥"));
        duel.Accept(Duel.Bob, Command.Take);
        duel.Accept(Duel.Alice, Command.Done);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♦"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Alice, Command.Attack("6♦"));
        duel.Accept(Duel.Alice, Command.Attack("7♥"));
        duel.Accept(Duel.Alice, Command.Attack("7♠"));

        duel.Accept(Duel.Alice, Command.Attack("7♣"));

        Assert.Equal(6, duel.View(Duel.Alice).Table.Count);
    }

    [Fact]
    public void AnyTrick_StopsAtTheCardsTheDefenderHeldWhenItStarted()
    {
        var duel = Duel.Deal(alice: "6♦ 6♥ 6♠ 6♣ 9♠ Q♥", bob: "7♦ 10♣ J♥ 9♥ A♦ K♦");
        duel.Accept(Duel.Alice, Command.Attack("6♦"));
        duel.Accept(Duel.Bob, Command.Defend("6♦", "7♦"));
        duel.Accept(Duel.Alice, Command.Done);
        duel.Accept(Duel.Bob, Command.Attack("10♣"));
        duel.Accept(Duel.Alice, Command.Take);
        duel.Accept(Duel.Bob, Command.Done);
        duel.Accept(Duel.Bob, Command.Attack("J♥"));
        duel.Accept(Duel.Alice, Command.Defend("J♥", "Q♥"));
        duel.Accept(Duel.Bob, Command.Done);
        Assert.Equal(new SeatView(Duel.Bob, 3), duel.View(Duel.Alice).Seats[1]);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "9♥"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Alice, Command.Attack("6♣"));

        var result = duel.Execute(Duel.Alice, Command.Attack("9♠"));

        Assert.Equal(RejectionReason.AttackLimitReached, result.Rejection);
    }

    private static Duel DealFiveAttackingCards()
    {
        var duel = Duel.Deal(alice: "6♦ 6♥ 6♠ 7♥ 7♠ 7♣", bob: "7♦ 8♦ 9♦ 10♦ J♦ Q♦");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♦"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Alice, Command.Attack("6♦"));
        duel.Accept(Duel.Alice, Command.Attack("7♥"));
        duel.Accept(Duel.Alice, Command.Attack("7♠"));
        return duel;
    }
}
