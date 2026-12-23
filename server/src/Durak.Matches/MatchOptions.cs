namespace Durak.Matches;

public sealed class MatchOptions
{
    public TimeSpan TurnTime { get; init; } = TimeSpan.FromSeconds(30);

    public TimeSpan BotDelay { get; init; } = TimeSpan.FromSeconds(10);
}
