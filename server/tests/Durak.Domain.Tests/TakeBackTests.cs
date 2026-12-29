using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class TakeBackTests
{
    private const string AliceHand = "6♥ 6♠ 9♥ 10♥ K♥ 7♠";
    private const string BobHand = "6♦ 6♣ 7♥ 8♥ J♥ 8♠";

    [Fact]
    public void TakenBackAttack_IsInTheHandAgainAndTheTurnIsOpen()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("9♥"));

        var events = duel.Accept(Duel.Alice, Command.TakeBack);

        Assert.Equal([new GameEvent.CardTakenBack(Duel.Alice, Cards.Card("9♥"))], events);
        var view = duel.View(Duel.Alice);
        Assert.Empty(view.Table);
        Assert.Equal(Cards.Hand(AliceHand), view.Hand);
        Assert.Contains(Command.Attack("K♥"), duel.Game.GetAvailableActions(Duel.Alice));
    }

    [Fact]
    public void TakenBackDefense_LeavesTheAttackUnbeaten()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "J♥"));

        duel.Accept(Duel.Bob, Command.TakeBack);

        Assert.Equal([new TableSlot(Cards.Card("6♥"), null)], duel.View(Duel.Bob).Table);
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));
    }

    [Fact]
    public void TakenBackTransfer_TurnsTheAttackAroundAgain()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Transfer("6♦"));

        duel.Accept(Duel.Bob, Command.TakeBack);

        var view = duel.View(Duel.Bob);
        Assert.Equal([new TableSlot(Cards.Card("6♥"), null)], view.Table);
        Assert.Equal((Duel.Alice, Duel.Bob), (view.Attacker, view.Defender));
    }

    [Fact]
    public void SeveralCardsInARow_AreTakenBackFromTheLastOne()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));

        var last = duel.Accept(Duel.Alice, Command.TakeBack);
        var first = duel.Accept(Duel.Alice, Command.TakeBack);

        Assert.Equal([new GameEvent.CardTakenBack(Duel.Alice, Cards.Card("6♠"))], last);
        Assert.Equal([new GameEvent.CardTakenBack(Duel.Alice, Cards.Card("6♥"))], first);
        Assert.Empty(duel.View(Duel.Alice).Table);
    }

    [Fact]
    public void OpponentsCard_CannotBeTakenBack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        AssertUnavailable(duel, Duel.Bob);
    }

    [Theory]
    [MemberData(nameof(Answers))]
    public void AnsweredCard_CannotBeTakenBack(GameCommand answer)
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        duel.Accept(Duel.Bob, answer);

        AssertUnavailable(duel, Duel.Alice);
    }

    public static TheoryData<GameCommand> Answers()
    {
        return new TheoryData<GameCommand>
        {
            Command.Defend("6♥", "7♥"),
            Command.Transfer("6♦"),
            Command.Take,
        };
    }

    [Fact]
    public void AnswerThatIsTakenBack_DoesNotOpenTheCardUnderItAgain()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        duel.Accept(Duel.Bob, Command.TakeBack);

        AssertUnavailable(duel, Duel.Alice);
        AssertUnavailable(duel, Duel.Bob);
    }

    [Fact]
    public void CardThrownInAfterTheDefenderTakes_CanBeTakenBack()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Take);
        duel.Accept(Duel.Alice, Command.Attack("6♠"));

        duel.Accept(Duel.Alice, Command.TakeBack);

        var view = duel.View(Duel.Alice);
        Assert.Equal((1, GamePhase.Taking), (view.Table.Count, view.Phase));
    }

    [Fact]
    public void CardThatClosedTheTrick_CannotBeTakenBack()
    {
        var duel = Duel.Deal(alice: "6♥ 6♠ 6♣ 7♦ 7♥ K♥", bob: "6♦ 7♠ 8♥ J♥ Q♥ 8♠");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Alice, Command.Attack("6♣"));
        duel.Accept(Duel.Bob, Command.Defend("6♠", "7♠"));
        duel.Accept(Duel.Bob, Command.Take);
        duel.Accept(Duel.Alice, Command.Attack("7♦"));

        var events = duel.Accept(Duel.Alice, Command.Attack("7♥"));

        Assert.Contains(new GameEvent.CardsTaken(Duel.Bob, 6), events);
        AssertUnavailable(duel, Duel.Alice);
    }

    [Fact]
    public void FourthTakeBack_IsRefusedToThatPlayerAlone()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        for (var taken = 0; taken < 3; taken++)
        {
            duel.Accept(Duel.Alice, Command.Attack("6♥"));
            duel.Accept(Duel.Alice, Command.TakeBack);
        }

        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        AssertUnavailable(duel, Duel.Alice);
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));
        duel.Accept(Duel.Bob, Command.TakeBack);
    }

    private static void AssertUnavailable(Duel duel, PlayerId player)
    {
        Assert.DoesNotContain(Command.TakeBack, duel.Game.GetAvailableActions(player));
        Assert.Equal(RejectionReason.TakeBackUnavailable, duel.Execute(player, Command.TakeBack).Rejection);
    }
}
