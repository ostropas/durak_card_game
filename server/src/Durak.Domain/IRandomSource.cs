namespace Durak.Domain;

public interface IRandomSource
{
    int NextBelow(int exclusiveMax);
}
