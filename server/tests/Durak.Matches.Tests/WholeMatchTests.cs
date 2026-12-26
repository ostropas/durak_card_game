using Durak.Contracts;
using Durak.Domain;
using Durak.Matches.Tests.Support;
using FsCheck.Xunit;

namespace Durak.Matches.Tests;

public sealed class WholeMatchTests
{
    [Property]
    public async Task APlayerFinishesAMatchAgainstTheBot(int seed)
    {
        var duel = HostedDuel.Shuffle(seed, bots: HostedDuel.Bob);

        var (_, end) = await new RandomClient(ReceiveAsync, envelope => duel.Send(HostedDuel.Alice, envelope), seed).PlayAsync();
        await duel.Completion;

        Assert.Equal(MatchPhase.Finished, end.Phase);
        Assert.True(duel.HasNoMessages(HostedDuel.Bob));

        Task<Envelope> ReceiveAsync()
        {
            if (duel.HasNoMessages(HostedDuel.Alice))
            {
                duel.Time.Advance(HostedDuel.BotThinkTime);
            }

            return duel.NextAsync(HostedDuel.Alice);
        }
    }

    [Property]
    public async Task TwoPlayersFinishAMatchAndSeeTheSameLoser(int seed)
    {
        var duel = HostedDuel.Shuffle(seed);

        var ends = await Task.WhenAll(
            Task.Run(Client(duel, HostedDuel.Alice, seed).PlayAsync),
            Task.Run(Client(duel, HostedDuel.Bob, ~seed).PlayAsync));
        await duel.Completion;

        Assert.Equal(ends[0].End.Loser, ends[1].End.Loser);
        Assert.Equal(ends[0].End.CardCounts, ends[1].End.CardCounts);
    }

    private static RandomClient Client(HostedDuel duel, PlayerId player, int seed)
    {
        return new RandomClient(() => duel.NextAsync(player), envelope => duel.Send(player, envelope), seed);
    }
}
