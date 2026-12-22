using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class TrickTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void Done_DiscardsABeatenTrickAndMakesTheDefenderAttack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        var events = duel.Accept(Duel.Alice, Command.Done);

        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Alice),
                new GameEvent.TrickBeaten(2),
                new GameEvent.TurnChanged(Duel.Bob, Duel.Alice),
            ],
            events);
        var view = duel.View(Duel.Alice);
        Assert.Empty(view.Table);
        Assert.Equal(2, view.DiscardCount);
        Assert.Equal(Duel.Bob, view.Attacker);
        Assert.Equal(Duel.Alice, view.Defender);
    }

    [Fact]
    public void Done_IsRejectedWhileACardIsUndefended()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var result = duel.Execute(Duel.Alice, Command.Done);

        Assert.Equal(RejectionReason.UndefendedCards, result.Rejection);
    }

    [Fact]
    public void Done_IsRejectedOnAnEmptyTable()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var result = duel.Execute(Duel.Alice, Command.Done);

        Assert.Equal(RejectionReason.EmptyTable, result.Rejection);
    }

    [Fact]
    public void Done_DefenderCannotEndTheTrick()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        var result = duel.Execute(Duel.Bob, Command.Done);

        Assert.Equal(RejectionReason.NotYourTurn, result.Rejection);
    }

    [Fact]
    public void Take_GivesTheTableToTheDefenderAndKeepsTheAttacker()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var takeEvents = duel.Accept(Duel.Bob, Command.Take);
        var doneEvents = duel.Accept(Duel.Alice, Command.Done);

        Assert.Equal([new GameEvent.TakeDeclared(Duel.Bob)], takeEvents);
        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Alice),
                new GameEvent.CardsTaken(Duel.Bob, 1),
                new GameEvent.TurnChanged(Duel.Alice, Duel.Bob),
            ],
            doneEvents);
        var view = duel.View(Duel.Bob);
        Assert.Equal([.. Cards.Hand(BobHand), Cards.Card("6♥")], view.Hand);
        Assert.Empty(view.Table);
        Assert.Equal(0, view.DiscardCount);
    }

    [Fact]
    public void Take_WaitsForTheAttackerBeforeTheCardsMove()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        duel.Accept(Duel.Bob, Command.Take);

        var view = duel.View(Duel.Bob);
        Assert.Equal(GamePhase.Taking, view.Phase);
        Assert.Equal(Cards.Hand(BobHand), view.Hand);
    }

    [Fact]
    public void Take_LetsTheAttackerAddCardsForTheDefenderToTake()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Take);

        duel.Accept(Duel.Alice, Command.Attack("6♦"));
        var events = duel.Accept(Duel.Alice, Command.Done);

        Assert.Contains(new GameEvent.CardsTaken(Duel.Bob, 2), events);
        Assert.Equal([.. Cards.Hand(BobHand), Cards.Card("6♥"), Cards.Card("6♦")], duel.View(Duel.Bob).Hand);
    }

    [Fact]
    public void Take_DefenderCannotDefendAfterwards()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Take);

        var result = duel.Execute(Duel.Bob, Command.Defend("6♥", "7♥"));

        Assert.Equal(RejectionReason.AlreadyTaking, result.Rejection);
    }

    [Fact]
    public void Take_CannotBeDeclaredTwice()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Take);

        var result = duel.Execute(Duel.Bob, Command.Take);

        Assert.Equal(RejectionReason.AlreadyTaking, result.Rejection);
    }

    [Fact]
    public void Take_NeedsAnUndefendedCard()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        var result = duel.Execute(Duel.Bob, Command.Take);

        Assert.Equal(RejectionReason.NothingToTake, result.Rejection);
    }

    [Fact]
    public void Take_AttackerCannotTake()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var result = duel.Execute(Duel.Alice, Command.Take);

        Assert.Equal(RejectionReason.NotYourTurn, result.Rejection);
    }

    [Fact]
    public void Draw_RefillsTheAttackerBeforeTheDefender()
    {
        var duel = Duel.Deal(AliceHand, BobHand, stock: "A♦");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        var events = duel.Accept(Duel.Alice, Command.Done);

        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Alice),
                new GameEvent.TrickBeaten(2),
                new GameEvent.CardsDrawn(Duel.Alice, 1),
                new GameEvent.TurnChanged(Duel.Bob, Duel.Alice),
            ],
            events);
        var view = duel.View(Duel.Alice);
        Assert.Contains(Cards.Card("A♦"), view.Hand);
        Assert.Equal(new SeatView(Duel.Bob, 5), view.Seats[1]);
        Assert.Equal(0, view.DeckCount);
    }

    [Fact]
    public void Draw_StartsWithTheAttackerWhateverTheSeat()
    {
        var duel = Duel.Deal(alice: "7♦ 9♥ 10♥ K♥ 9♦ 6♥", bob: "6♦ 8♥ J♥ Q♥ 7♥ 8♦", stock: "A♦");
        duel.Accept(Duel.Bob, Command.Attack("7♥"));
        duel.Accept(Duel.Alice, Command.Defend("7♥", "9♥"));

        var events = duel.Accept(Duel.Bob, Command.Done);

        Assert.Contains(new GameEvent.CardsDrawn(Duel.Bob, 1), events);
        Assert.Contains(Cards.Card("A♦"), duel.View(Duel.Bob).Hand);
        Assert.Equal(new SeatView(Duel.Alice, 5), duel.View(Duel.Bob).Seats[0]);
    }

    [Fact]
    public void Draw_SkipsADefenderWhoAlreadyHoldsSixCards()
    {
        var duel = Duel.Deal(AliceHand, BobHand, stock: "Q♦ K♦ A♦");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Take);

        var events = duel.Accept(Duel.Alice, Command.Done);

        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Alice),
                new GameEvent.CardsTaken(Duel.Bob, 1),
                new GameEvent.CardsDrawn(Duel.Alice, 1),
                new GameEvent.TurnChanged(Duel.Alice, Duel.Bob),
            ],
            events);
        var view = duel.View(Duel.Alice);
        Assert.Contains(Cards.Card("Q♦"), view.Hand);
        Assert.Equal(2, view.DeckCount);
    }
}
