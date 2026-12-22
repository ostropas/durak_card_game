using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class AvailableActionsTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void Actions_AttackerMayOpenWithAnyCardWhileTheDefenderWaits()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        var expected = AliceHand.Split(' ').Select(Command.Attack).ToHashSet();
        Assert.Equal(expected, duel.Game.GetAvailableActions(Duel.Alice).ToHashSet());
        Assert.Empty(duel.Game.GetAvailableActions(Duel.Bob));
    }

    [Fact]
    public void Actions_DefenderMayTakeOrCoverWithABeatingCard()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("9♥"));

        var actions = duel.Game.GetAvailableActions(Duel.Bob);

        HashSet<GameCommand> expected =
        [
            Command.Take,
            Command.Defend("9♥", "J♥"),
            Command.Defend("9♥", "Q♥"),
            Command.Defend("9♥", "7♦"),
            Command.Defend("9♥", "8♦"),
        ];
        Assert.Equal(expected, actions.ToHashSet());
    }

    [Fact]
    public void Actions_AttackerMayFinishOrThrowInAfterADefense()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        duel.Accept(Duel.Alice, Command.Attack("6♥"));
        duel.Accept(Duel.Bob, Command.Defend("6♥", "7♥"));

        var actions = duel.Game.GetAvailableActions(Duel.Alice);

        HashSet<GameCommand> expected = [Command.Done, Command.Attack("6♦")];
        Assert.Equal(expected, actions.ToHashSet());
    }

    [Fact]
    public void Actions_AreEmptyForAPlayerWithoutASeat()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        var stranger = new PlayerId(new Guid(3, 0, 0, new byte[8]));

        Assert.Empty(duel.Game.GetAvailableActions(stranger));
    }
}
