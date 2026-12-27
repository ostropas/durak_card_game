using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class ConcedeTests
{
    private const string AliceHand = "6♦ 6♥ 6♠ 7♥ 7♠ 7♣";
    private const string BobHand = "7♦ 8♦ 9♦ 10♦ J♦ Q♦";

    private static readonly GameCommand Concede = new GameCommand.Concede();

    [Fact]
    public void Concede_EndsTheGameWithThePlayerAsTheLoser()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var events = duel.Accept(Duel.Bob, Concede);

        Assert.Equal([new GameEvent.PlayerConceded(Duel.Bob), new GameEvent.GameEnded(Duel.Bob)], events);
        var view = duel.View(Duel.Alice);
        Assert.Equal(GamePhase.Finished, view.Phase);
        Assert.Equal(Duel.Bob, view.Loser);
    }

    [Fact]
    public void Concede_AtAFullTable_LeavesItsCardsWhereTheyAre()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♦"));
        duel.Accept(Duel.Alice, Command.Attack("6♠"));
        duel.Accept(Duel.Alice, Command.Attack("6♦"));
        duel.Accept(Duel.Alice, Command.Attack("7♥"));
        duel.Accept(Duel.Alice, Command.Attack("7♠"));

        var events = duel.Accept(Duel.Alice, Concede);

        Assert.Equal([new GameEvent.PlayerConceded(Duel.Alice), new GameEvent.GameEnded(Duel.Alice)], events);
        var view = duel.View(Duel.Bob);
        Assert.Equal(5, view.Table.Count);
        Assert.Equal(0, view.DiscardCount);
        Assert.Equal(Duel.Alice, view.Loser);
    }

    [Fact]
    public void Concede_IsNotOfferedAsAMove()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        Assert.DoesNotContain(Concede, duel.Game.GetAvailableActions(Duel.Alice));
        Assert.DoesNotContain(Concede, duel.Game.GetAvailableActions(Duel.Bob));
    }

    [Fact]
    public void Concede_IsRejectedOnceTheGameIsOver()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Bob, Concede);

        var result = duel.Execute(Duel.Alice, Concede);

        Assert.Equal(RejectionReason.GameFinished, result.Rejection);
        Assert.Equal(Duel.Bob, duel.View(Duel.Alice).Loser);
    }

    [Fact]
    public void Concede_IsRejectedFromAPlayerWithoutASeat()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var result = duel.Execute(new PlayerId(Guid.NewGuid()), Concede);

        Assert.Equal(RejectionReason.NotSeated, result.Rejection);
        Assert.Equal(GamePhase.Attack, duel.View(Duel.Alice).Phase);
    }
}
