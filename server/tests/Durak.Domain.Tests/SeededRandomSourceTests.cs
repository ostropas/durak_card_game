namespace Durak.Domain.Tests;

public sealed class SeededRandomSourceTests
{
    private static readonly byte[] Seed = [.. Enumerable.Range(0, SeededRandomSource.SeedLength).Select(index => (byte)index)];

    [Fact]
    public void NextBelow_ProducesTheSequenceFixedForASeed()
    {
        var source = new SeededRandomSource(Seed);

        var values = Enumerable.Range(0, 12).Select(_ => source.NextBelow(36)).ToList();

        Assert.Equal([9, 1, 12, 28, 20, 18, 25, 33, 8, 20, 11, 12], values);
    }

    [Fact]
    public void NextBelow_DiscardsValuesThatWouldFavourLowResults()
    {
        var source = new SeededRandomSource(Seed);

        var values = Enumerable.Range(0, 6).Select(_ => source.NextBelow(1_500_000_000)).ToList();

        Assert.Equal([15062697, 333630264, 532118224, 733840268, 19531602, 197456317], values);
    }

    [Fact]
    public void NextBelow_DiffersForAnotherSeed()
    {
        byte[] otherSeed = [.. Seed];
        otherSeed[^1]++;
        var first = new SeededRandomSource(Seed);
        var second = new SeededRandomSource(otherSeed);

        var firstValues = Enumerable.Range(0, 12).Select(_ => first.NextBelow(36)).ToList();
        var secondValues = Enumerable.Range(0, 12).Select(_ => second.NextBelow(36)).ToList();

        Assert.NotEqual(firstValues, secondValues);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(36)]
    public void NextBelow_StaysUnderTheBound(int exclusiveMax)
    {
        var source = new SeededRandomSource(Seed);

        var values = Enumerable.Range(0, 500).Select(_ => source.NextBelow(exclusiveMax)).ToList();

        Assert.All(values, value => Assert.InRange(value, 0, exclusiveMax - 1));
        Assert.Equal(exclusiveMax, values.Distinct().Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NextBelow_RejectsABoundBelowOne(int exclusiveMax)
    {
        var source = new SeededRandomSource(Seed);

        Assert.Throws<ArgumentOutOfRangeException>(() => source.NextBelow(exclusiveMax));
    }

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    public void Constructor_RejectsASeedOfTheWrongLength(int length)
    {
        Assert.Throws<ArgumentException>(() => new SeededRandomSource(new byte[length]));
    }
}
