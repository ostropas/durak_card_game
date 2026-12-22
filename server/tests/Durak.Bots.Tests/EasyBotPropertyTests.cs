using Durak.Domain;
using FsCheck.Xunit;

namespace Durak.Bots.Tests;

public sealed class EasyBotPropertyTests
{
    [Property]
    public void TwoBotsAlwaysFinishTheGameWithListedActions(int seed)
    {
        var (_, view) = BotGame.Play(seed);

        Assert.Equal(GamePhase.Finished, view.Phase);
    }

    [Property]
    public void SameSeedReplaysTheSameBotGame(int seed)
    {
        var (first, _) = BotGame.Play(seed);
        var (second, _) = BotGame.Play(seed);

        Assert.NotEmpty(first);
        Assert.Equal(first, second);
    }
}
