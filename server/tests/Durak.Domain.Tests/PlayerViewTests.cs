using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class PlayerViewTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public void View_HoldsTheOwnHandAndCardCountsForEverySeat()
    {
        var duel = Duel.Deal(AliceHand, BobHand, stock: "A♦");
        duel.Accept(Duel.Alice, Command.Attack("6♥"));

        var view = duel.View(Duel.Bob);

        Assert.Equal(Cards.Hand(BobHand), view.Hand);
        Assert.Equal([new SeatView(Duel.Alice, 5), new SeatView(Duel.Bob, 6)], view.Seats);
        Assert.Equal(1, view.DeckCount);
    }

    [Fact]
    public void View_IsRefusedToAPlayerWithoutASeat()
    {
        var duel = Duel.Deal(AliceHand, BobHand);
        var stranger = new PlayerId(new Guid(3, 0, 0, new byte[8]));

        Assert.Throws<ArgumentException>(() => duel.View(stranger));
    }
}
