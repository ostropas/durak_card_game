using Durak.Contracts;
using Durak.Matches.Tests.Support;
using FsCheck.Xunit;

namespace Durak.Matches.Tests;

public sealed class WholeMatchTests
{
    [Property]
    public async Task APlayerFinishesAMatchAgainstTheBot(int seed)
    {
        var duel = HostedDuel.Shuffle(seed, bots: HostedDuel.Bob);

        var end = await new RandomClient(duel, HostedDuel.Alice, seed).PlayAsync();
        await duel.Completion;

        Assert.Equal(MatchPhase.Finished, end.Phase);
        Assert.True(duel.HasNoMessages(HostedDuel.Bob));
    }

    [Property]
    public async Task TwoPlayersFinishAMatchAndSeeTheSameLoser(int seed)
    {
        var duel = HostedDuel.Shuffle(seed);

        var ends = await Task.WhenAll(
            Task.Run(new RandomClient(duel, HostedDuel.Alice, seed).PlayAsync),
            Task.Run(new RandomClient(duel, HostedDuel.Bob, ~seed).PlayAsync));
        await duel.Completion;

        Assert.Equal(ends[0].Loser, ends[1].Loser);
        Assert.Equal(ends[0].CardCounts, ends[1].CardCounts);
    }
}
