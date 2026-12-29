using Durak.Domain;
using Durak.Domain.Tests.Support;

namespace Durak.Bots.Tests;

public sealed class EasyBotTests
{
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void Attack_OpensWithTheLowestPlainCard()
    {
        var duel = Duel.Deal(alice: "9♥ 6♦ K♥ 7♠ 10♣ 8♥", bob: "7♥ 8♠ J♥ Q♥ 7♦ 8♦");

        Assert.Equal(Command.Attack("7♠"), Choose(duel, Duel.Alice));
    }

    [Fact]
    public void Attack_PlaysATrumpWhenTheHandHoldsNothingElse()
    {
        var duel = Duel.Deal(alice: "6♦ 7♦ 8♦ 9♦ 10♦ J♦", bob: "6♥ 7♥ 8♥ 9♥ 10♥ J♥", stock: "Q♦");

        Assert.Equal(Command.Attack("6♦"), Choose(duel, Duel.Alice));
    }

    [Fact]
    public void Defend_UsesTheLowestCardThatBeats()
    {
        var duel = Duel.Deal(alice: "6♥ 9♠ 10♣ K♠ 6♦ 9♦", BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        Assert.Equal(Command.Defend("6♥", "7♥"), Choose(duel, Duel.Bob));
    }

    [Fact]
    public void Defend_SpendsItsLowestTrumpWithoutAPlainAnswer()
    {
        var duel = Duel.Deal(alice: "6♥ 9♠ 10♣ K♠ 6♦ 9♦", BobHand);
        duel.Accept(Duel.Alice, Command.Attack("K♠"));

        Assert.Equal(Command.Defend("K♠", "7♦"), Choose(duel, Duel.Bob));
    }

    [Fact]
    public void Defend_TakesACardItCannotBeat()
    {
        var duel = Duel.Deal(alice: "A♥ 9♠ 10♣ K♠ 6♠ 9♣", bob: "7♥ 8♥ J♥ Q♥ 7♣ 8♣", stock: "6♦");
        duel.Accept(Duel.Alice, Command.Attack("A♥"));

        Assert.Equal(Command.Take, Choose(duel, Duel.Bob));
    }

    [Fact]
    public void Defend_TakesAtOnceWhenOnlySomeCardsCanBeBeaten()
    {
        var duel = Duel.Deal(alice: "6♥ 6♠ 10♣ K♠ 9♠ 9♣", bob: "7♥ 8♥ J♥ Q♥ 7♣ 8♣", stock: "6♦");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));

        Assert.Equal(Command.Take, Choose(duel, Duel.Bob));
    }

    [Fact]
    public void Transfer_GoesBeforeADefense()
    {
        var duel = Duel.Deal(alice: "7♥ 9♠ 10♣ K♠ 6♦ 9♦", bob: "8♥ 7♠ J♥ Q♥ 7♦ 8♦");
        duel.Accept(Duel.Alice, Command.Attack("7♥"));

        Assert.Equal(Command.Transfer("7♠"), Choose(duel, Duel.Bob));
    }

    [Fact]
    public void Transfer_DoesNotSpendATrump()
    {
        var duel = Duel.Deal(alice: "7♠ 9♠ 10♣ K♠ 6♦ 9♦", bob: "8♠ 8♥ J♥ Q♥ 7♦ 8♦");
        duel.Accept(Duel.Alice, Command.Attack("7♠"));

        Assert.Contains(Command.Transfer("7♦"), duel.Game.GetAvailableActions(Duel.Bob));
        Assert.Equal(Command.Defend("7♠", "8♠"), Choose(duel, Duel.Bob));
    }

    [Fact]
    public void ThrowIn_AddsTheLowestPlainCardOfAMatchingRank()
    {
        var duel = Duel.Deal(alice: "6♥ 7♠ 6♠ K♠ 6♦ 9♦", BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        Assert.Equal(Command.Attack("6♠"), Choose(duel, Duel.Alice));
    }

    [Fact]
    public void ThrowIn_KeepsItsTrumpsAndEndsTheTrick()
    {
        var duel = Duel.Deal(alice: "6♥ 9♠ 10♣ K♠ 6♦ 9♦", BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        Assert.Equal(Command.Done, Choose(duel, Duel.Alice));
    }

    [Fact]
    public void ThrowIn_WaitsForTheDefenderRatherThanAddATrump()
    {
        var duel = Duel.Deal(alice: "6♥ 9♠ 10♣ K♠ 6♦ 9♦", BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        Assert.Equal([Command.Attack("6♦"), Command.TakeBack], duel.Game.GetAvailableActions(Duel.Alice));
        Assert.Null(Choose(duel, Duel.Alice));
    }

    [Fact]
    public void Choose_WaitsWhenThereIsNothingToDo()
    {
        var duel = Duel.Deal(alice: "6♥ 9♠ 10♣ K♠ 6♦ 9♦", BobHand);

        Assert.Null(Choose(duel, Duel.Bob));
    }

    private static GameCommand? Choose(Duel duel, PlayerId player)
    {
        return EasyBot.Choose(duel.View(player), duel.Game.GetAvailableActions(player));
    }
}
