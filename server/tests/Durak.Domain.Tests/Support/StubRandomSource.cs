namespace Durak.Domain.Tests.Support;

internal sealed class StubRandomSource(int value) : IRandomSource
{
    public int NextBelow(int exclusiveMax)
    {
        return value;
    }
}
