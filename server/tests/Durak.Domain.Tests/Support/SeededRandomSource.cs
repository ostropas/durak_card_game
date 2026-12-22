namespace Durak.Domain.Tests.Support;

internal sealed class SeededRandomSource(int seed) : IRandomSource
{
    private readonly Random _random = new(seed);

    public int NextBelow(int exclusiveMax)
    {
        return _random.Next(exclusiveMax);
    }
}
