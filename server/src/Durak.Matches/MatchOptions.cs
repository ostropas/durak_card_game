namespace Durak.Matches;

public sealed class MatchOptions
{
    public TimeSpan ReturnTime { get; init; } = TimeSpan.FromSeconds(15);

    public TimeSpan MinBotThinkTime { get; init; } = TimeSpan.FromSeconds(0.7);

    public TimeSpan MaxBotThinkTime { get; init; } = TimeSpan.FromSeconds(1.5);

    public TimeSpan TakeBackTime { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan BotDelay { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan TutorialBotDelay { get; init; } = TimeSpan.FromSeconds(1);

    public TimeSpan TutorialReturnTime { get; init; } = TimeSpan.FromMinutes(2);

    public TimeSpan SeatingTime { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan LogTimeout { get; init; } = TimeSpan.FromSeconds(5);
}
