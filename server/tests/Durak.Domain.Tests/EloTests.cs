using FsCheck.Xunit;

namespace Durak.Domain.Tests;

public sealed class EloTests
{
    [Theory]
    [InlineData(1000, 1000, Elo.Win, 16)]
    [InlineData(1000, 1000, Elo.Draw, 0)]
    [InlineData(1000, 1000, Elo.Loss, -16)]
    [InlineData(1400, 1000, Elo.Win, 3)]
    [InlineData(1400, 1000, Elo.Draw, -13)]
    [InlineData(1400, 1000, Elo.Loss, -29)]
    [InlineData(1000, 1400, Elo.Win, 29)]
    [InlineData(1800, 1000, Elo.Win, 0)]
    public void Change_DependsOnHowExpectedTheResultWas(int rating, int opponentRating, double score, int expected)
    {
        Assert.Equal(expected, Elo.Change(rating, opponentRating, score));
    }

    [Property]
    public bool Change_TakesFromOneWhatItGivesToTheOther(short rating, short opponentRating, bool isDraw)
    {
        var (score, opponentScore) = isDraw ? (Elo.Draw, Elo.Draw) : (Elo.Win, Elo.Loss);

        return Elo.Change(rating, opponentRating, score) == -Elo.Change(opponentRating, rating, opponentScore);
    }
}
