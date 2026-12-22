using Durak.Domain.Tests.Support;

namespace Durak.Domain.Tests;

public sealed class CardTests
{
    [Theory]
    [InlineData("7♥", "6♥", true)]
    [InlineData("6♥", "7♥", false)]
    [InlineData("6♠", "A♥", true)]
    [InlineData("A♦", "6♥", false)]
    [InlineData("A♥", "6♠", false)]
    [InlineData("7♠", "6♠", true)]
    [InlineData("6♠", "7♠", false)]
    public void Beats_FollowsSuitRankAndTrump(string card, string attack, bool expected)
    {
        var beats = Cards.Card(card).Beats(Cards.Card(attack), Suit.Spades);

        Assert.Equal(expected, beats);
    }
}
