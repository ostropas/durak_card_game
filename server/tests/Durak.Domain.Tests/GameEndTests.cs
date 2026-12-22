using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class GameEndTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void End_DefenderLosesWhenTheAttackerShedsTheLastCard()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var events = LetBobTakeEveryCard(duel);

        Assert.Equal(
            [
                new GameEvent.TakeDeclared(Duel.Bob),
                new GameEvent.CardsTaken(Duel.Bob, 1),
                new GameEvent.GameEnded(Duel.Bob),
            ],
            events);
        var view = duel.View(Duel.Alice);
        Assert.Equal(GamePhase.Finished, view.Phase);
        Assert.Equal(Duel.Bob, view.Loser);
    }

    [Fact]
    public void End_IsADrawWhenBothHandsEmptyInTheSameTrick()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        PlayBeatenTrick(duel, Duel.Alice, "6♥", Duel.Bob, "7♥");
        PlayBeatenTrick(duel, Duel.Bob, "8♥", Duel.Alice, "9♥");
        PlayBeatenTrick(duel, Duel.Alice, "10♥", Duel.Bob, "J♥");
        PlayBeatenTrick(duel, Duel.Bob, "Q♥", Duel.Alice, "K♥");
        PlayBeatenTrick(duel, Duel.Alice, "6♦", Duel.Bob, "7♦");
        duel.Accept(Duel.Bob, Command.Attack("8♦"));

        var events = duel.Accept(Duel.Alice, Command.Defend("8♦", "9♦"));

        Assert.Equal(
            [
                new GameEvent.CardDefended(Duel.Alice, Cards.Card("8♦"), Cards.Card("9♦")),
                new GameEvent.TrickBeaten(2),
                new GameEvent.GameEnded(null),
            ],
            events);
        var view = duel.View(Duel.Alice);
        Assert.Equal(GamePhase.Finished, view.Phase);
        Assert.Null(view.Loser);
    }

    [Fact]
    public void End_RejectsEveryLaterCommand()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        LetBobTakeEveryCard(duel);

        var result = duel.Execute(Duel.Bob, Command.Attack("7♥"));

        Assert.Equal(RejectionReason.GameFinished, result.Rejection);
    }

    [Fact]
    public void Execute_RejectsAPlayerWithoutASeat()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        var stranger = new PlayerId(new Guid(3, 0, 0, new byte[8]));

        var result = duel.Execute(stranger, Command.Attack("6♥"));

        Assert.Equal(RejectionReason.NotSeated, result.Rejection);
    }

    private static IReadOnlyList<GameEvent> LetBobTakeEveryCard(Duel duel)
    {
        IReadOnlyList<GameEvent> lastTake = [];

        foreach (var card in AliceHand.Split(' '))
        {
            duel.Accept(Duel.Alice, Command.Attack(card));
            lastTake = duel.Accept(Duel.Bob, Command.Take);

            if (duel.View(Duel.Alice).Hand.Count > 0)
            {
                duel.Accept(Duel.Alice, Command.Done);
            }
        }

        return lastTake;
    }

    private static void PlayBeatenTrick(Duel duel, PlayerId attacker, string attack, PlayerId defender, string defense)
    {
        duel.Accept(attacker, Command.Attack(attack));
        duel.Accept(defender, Command.Defend(attack, defense));
        duel.Accept(attacker, Command.Done);
    }
}
