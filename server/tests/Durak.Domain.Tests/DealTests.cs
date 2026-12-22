using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class DealTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Create_DealsSixCardsToEverySeatAndKeepsTheRestInTheDeck(int seatCount)
    {
        var seats = Seats(seatCount);

        var game = DurakGame.Create(seats, new TestRandomSource(7));

        var views = seats.Select(game.GetViewFor).ToList();
        Assert.All(views, view => Assert.Equal(6, view.Hand.Count));
        Assert.Equal(Cards.StandardDeck().Count - (6 * seatCount), views[0].DeckCount);
    }

    [Fact]
    public void Create_ShufflesTheWholeStandardDeck()
    {
        var seats = Seats(6);

        var game = DurakGame.Create(seats, new TestRandomSource(7));

        var dealt = seats.SelectMany(seat => game.GetViewFor(seat).Hand).ToList();
        Assert.Equal(Cards.StandardDeck().Count, dealt.Count);
        Assert.Equal(Cards.StandardDeck().ToHashSet(), dealt.ToHashSet());
    }

    [Fact]
    public void Create_DealsTheGameFixedForASeed()
    {
        byte[] seed = [.. Enumerable.Range(0, SeededRandomSource.SeedLength).Select(index => (byte)index)];

        var game = DurakGame.Create([Duel.Alice, Duel.Bob], new SeededRandomSource(seed));

        Assert.Equal(Cards.Hand("J♠ 7♦ 8♣ 10♦ 6♣ 9♣"), game.GetViewFor(Duel.Alice).Hand);
        Assert.Equal(Cards.Hand("7♥ A♣ J♥ 7♣ 10♣ 6♥"), game.GetViewFor(Duel.Bob).Hand);
        Assert.Equal(Cards.Card("6♦"), game.GetViewFor(Duel.Alice).Trump);
    }

    [Fact]
    public void Create_DealsOneCardAtATimeFromTheTop()
    {
        var duel = Duel.Deal(AliceHand, BobHand);

        Assert.Equal(Cards.Hand(AliceHand), duel.View(Duel.Alice).Hand);
        Assert.Equal(Cards.Hand(BobHand), duel.View(Duel.Bob).Hand);
    }

    [Fact]
    public void Create_ShowsTheLastCardOfTheDeckAsTrump()
    {
        var duel = Duel.Deal(AliceHand, BobHand, stock: "J♣ A♣");

        Assert.Equal(Cards.Card("A♣"), duel.View(Duel.Alice).Trump);
    }

    [Fact]
    public void Create_LetsTheLowestTrumpHolderAttackFirst()
    {
        var duel = Duel.Deal(alice: "7♦ 9♥ 10♥ K♥ 9♦ 6♥", bob: "6♦ 8♥ J♥ Q♥ 7♥ 8♦");

        var view = duel.View(Duel.Alice);
        Assert.Equal(Duel.Bob, view.Attacker);
        Assert.Equal(Duel.Alice, view.Defender);
    }

    [Fact]
    public void Create_AsksTheRandomSourceForTheFirstAttackerWhenNobodyHoldsATrump()
    {
        var duel = Duel.Deal(alice: "6♥ 7♥ 8♥ 9♥ 10♥ J♥", bob: "6♠ 7♠ 8♠ 9♠ 10♠ J♠", stock: "A♦", randomValue: 1);

        Assert.Equal(Duel.Bob, duel.View(Duel.Alice).Attacker);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Create_RejectsASeatCountOutsideTwoToSix(int seatCount)
    {
        Assert.Throws<ArgumentException>(() => DurakGame.Create(Seats(seatCount), new TestRandomSource(7)));
    }

    [Fact]
    public void Create_RejectsAPlayerSeatedTwice()
    {
        Assert.Throws<ArgumentException>(() => DurakGame.Create([Duel.Alice, Duel.Alice], new TestRandomSource(7)));
    }

    [Fact]
    public void Create_RejectsADeckTooSmallToDeal()
    {
        var deck = Cards.StandardDeck().Take(11).ToList();

        Assert.Throws<ArgumentException>(() => DurakGame.Create([Duel.Alice, Duel.Bob], deck, new StubRandomSource(0)));
    }

    [Fact]
    public void Create_RejectsADeckThatRepeatsACard()
    {
        var deck = Cards.StandardDeck().Take(12).Append(Cards.StandardDeck()[0]).ToList();

        Assert.Throws<ArgumentException>(() => DurakGame.Create([Duel.Alice, Duel.Bob], deck, new StubRandomSource(0)));
    }

    private static List<PlayerId> Seats(int count)
    {
        return [.. Enumerable.Range(1, count).Select(number => new PlayerId(new Guid(number, 0, 0, new byte[8])))];
    }
}
