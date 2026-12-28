namespace Durak.Domain;

public static class Elo
{
    public const double Win = 1;
    public const double Draw = 0.5;
    public const double Loss = 0;

    private const int MaxChange = 32;
    private const double Scale = 400;

    public static int Change(int rating, int opponentRating, double score)
    {
        var expected = 1 / (1 + Math.Pow(10, (opponentRating - rating) / Scale));
        return (int)Math.Round(MaxChange * (score - expected), MidpointRounding.AwayFromZero);
    }
}
