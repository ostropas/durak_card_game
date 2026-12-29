using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class TransferTests
{
    private const string AliceHand = "6♥ 6♠ 9♥ 10♥ K♥ 7♠";
    private const string BobHand = "6♦ 6♣ 7♥ 8♥ J♥ 8♠";

    [Fact]
    public void Transfer_AddsTheCardAndTurnsTheAttackAround()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var events = duel.Accept(Duel.Bob, Command.Transfer("6♦"));

        Assert.Equal([new GameEvent.CardTransferred(Duel.Bob, Cards.Card("6♦"))], events);
        var view = duel.View(Duel.Bob);
        Assert.Equal([new TableSlot(Cards.Card("6♥"), null), new TableSlot(Cards.Card("6♦"), null)], view.Table);
        Assert.DoesNotContain(Cards.Card("6♦"), view.Hand);
        Assert.Equal((Duel.Bob, Duel.Alice), (view.Attacker, view.Defender));
    }

    [Fact]
    public void Transfer_GoesOnWhileTheNextHandHoldsACardForEveryAttack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Transfer("6♦"));
        duel.Accept(Duel.Alice, Command.Transfer("6♠"));

        duel.Accept(Duel.Bob, Command.Transfer("6♣"));

        var view = duel.View(Duel.Alice);
        Assert.Equal((4, 4), (view.Table.Count, view.Hand.Count));
        Assert.Equal(Duel.Alice, view.Defender);
    }

    [Fact]
    public void Transfer_NeedsACardInTheNextHandForEveryAttack()
    {
        var duel = Duel.Deal(alice: "6♥ 6♠ 6♣ 9♥ 10♥ K♥", bob: "6♦ 7♥ 8♥ J♥ Q♥ 8♠");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Alice, Command.Attack("6♣"));

        var result = duel.Execute(Duel.Bob, Command.Transfer("6♦"));

        Assert.Equal(RejectionReason.AttackLimitReached, result.Rejection);
        Assert.Equal(Duel.Bob, duel.View(Duel.Bob).Defender);
    }

    [Fact]
    public void Transfer_NeedsAnotherPlayerWithCards()
    {
        var duel = Duel.Deal(alice: "6♠ 9♥ 10♥ K♥ A♥ 7♣", bob: "7♦ 7♥ 8♥ J♥ Q♥ 8♠");
        foreach (var card in new[] { "6♠", "9♥", "10♥", "K♥", "A♥" })
        {
            duel.Accept(Duel.Alice, Command.Attack(card));
            duel.Accept(Duel.Bob, Command.Take);
            duel.Accept(Duel.Alice, Command.Done);
        }

        duel.Accept(Duel.Alice, Command.Attack("7♣"));

        Assert.Equal(RejectionReason.AttackLimitReached, duel.Execute(Duel.Bob, Command.Transfer("7♦")).Rejection);
    }

    [Fact]
    public void Transfer_NeedsTheRankOfTheAttack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        Assert.Equal(RejectionReason.RankNotOnTable, duel.Execute(Duel.Bob, Command.Transfer("7♥")).Rejection);
    }

    [Fact]
    public void Transfer_IsOverOnceACardIsBeaten()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        Assert.Equal(RejectionReason.DefenseStarted, duel.Execute(Duel.Bob, Command.Transfer("6♦")).Rejection);
    }

    [Fact]
    public void Transfer_IsOverOnceTheDefenderTakes()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Take);

        Assert.Equal(RejectionReason.AlreadyTaking, duel.Execute(Duel.Bob, Command.Transfer("6♦")).Rejection);
    }

    [Fact]
    public void Transfer_IsOnlyForTheDefender()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        Assert.Equal(RejectionReason.NotYourTurn, duel.Execute(Duel.Alice, Command.Transfer("6♠")).Rejection);
    }

    [Fact]
    public void Transfer_NeedsAnAttack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        Assert.Equal(RejectionReason.EmptyTable, duel.Execute(Duel.Bob, Command.Transfer("6♦")).Rejection);
    }

    [Fact]
    public void Transfer_NeedsACardFromTheOwnHand()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        Assert.Equal(RejectionReason.CardNotInHand, duel.Execute(Duel.Bob, Command.Transfer("6♠")).Rejection);
    }

    [Fact]
    public void Actions_AfterATransferBelongToTheNewRoles()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Transfer("6♦"));

        HashSet<GameCommand> expected =
        [
            Command.Take,
            Command.Transfer("6♠"),
            Command.Defend("6♥", "9♥"),
            Command.Defend("6♥", "10♥"),
            Command.Defend("6♥", "K♥"),
            Command.Defend("6♥", "6♠"),
            Command.Defend("6♥", "7♠"),
            Command.Defend("6♦", "6♠"),
            Command.Defend("6♦", "7♠"),
        ];
        Assert.Equal(expected, duel.Game.GetAvailableActions(Duel.Alice).ToHashSet());
        Assert.Equal([Command.Attack("6♣"), Command.TakeBack], duel.Game.GetAvailableActions(Duel.Bob));
    }

    [Fact]
    public void TakenAfterATransfer_LeavesTheTransferringPlayerAttacking()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Transfer("6♦"));
        duel.Accept(Duel.Alice, Command.Take);

        var events = duel.Accept(Duel.Bob, Command.Done);

        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Bob),
                new GameEvent.CardsTaken(Duel.Alice, 2),
                new GameEvent.TurnChanged(Duel.Bob, Duel.Alice),
            ],
            events);
    }

    [Fact]
    public void BeatenAfterATransfer_GivesTheAttackToTheNewDefenderWhoDrawsLast()
    {
        var duel = Duel.Deal(AliceHand, BobHand, stock: "Q♥ Q♦ A♠");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Transfer("6♦"));
        duel.Accept(Duel.Alice, Command.Defend("6♥", "9♥"));
        duel.Accept(Duel.Alice, Command.Defend("6♦", "7♠"));

        var events = duel.Accept(Duel.Bob, Command.Done);

        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Bob),
                new GameEvent.TrickBeaten(4),
                new GameEvent.CardsDrawn(Duel.Bob, 1),
                new GameEvent.CardsDrawn(Duel.Alice, 2),
                new GameEvent.TurnChanged(Duel.Alice, Duel.Bob),
            ],
            events);
    }

    [Fact]
    public void Transfer_BetweenThreePlayersGoesToTheNextSeatAndNotBack()
    {
        var carol = new PlayerId(new Guid(3, 0, 0, new byte[8]));
        IReadOnlyList<Card>[] hands = [Cards.Hand("6♥ 9♥ 10♥ K♥ 7♣ 6♠"), Cards.Hand("6♦ 7♥ 8♥ J♥ 8♣ 9♣"), Cards.Hand("7♦ Q♥ 8♦ 9♦ 10♣ J♣")];
        var deck = Enumerable.Range(0, 6).SelectMany(round => hands.Select(hand => hand[round])).Concat(Cards.Hand("Q♣ K♣ A♣ A♦ A♠")).ToList();
        var game = DurakGame.Create([Duel.Alice, Duel.Bob, carol], deck, new StubRandomSource(0));
        game.Execute(Duel.Alice, Command.Attack("6♥"));

        game.Execute(Duel.Bob, Command.Transfer("6♦"));

        var view = game.GetViewFor(carol);
        Assert.Equal((Duel.Bob, carol), (view.Attacker, view.Defender));

        game.Execute(carol, Command.Defend("6♥", "Q♥"));
        game.Execute(carol, Command.Defend("6♦", "7♦"));
        game.Execute(Duel.Alice, Command.Done);
        var events = game.Execute(Duel.Bob, Command.Done).Events;

        Assert.Equal(
            [
                new GameEvent.PlayerDone(Duel.Bob),
                new GameEvent.TrickBeaten(4),
                new GameEvent.CardsDrawn(Duel.Bob, 1),
                new GameEvent.CardsDrawn(Duel.Alice, 1),
                new GameEvent.CardsDrawn(carol, 2),
                new GameEvent.TurnChanged(carol, Duel.Alice),
            ],
            events);
    }
}
