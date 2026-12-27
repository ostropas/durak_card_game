using Durak.Contracts;
using Durak.Matches.Tests.Support;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class ConcededMatchTests
{
    private const string AliceHand = "6♦ 9♣ 10♠ J♥ Q♥ K♥";
    private const string BobHand = "7♦ 8♦ Q♣ K♣ Q♠ K♠";
    private const string Stock = "7♥ 8♥ A♦";

    private static readonly MatchEvent[] ConcededByAlice =
    [
        new(MatchEventKind.Conceded, 0, null, null, 0),
        new(MatchEventKind.GameEnded, 0, null, null, 0),
    ];

    [Fact]
    public async Task PlayerWhoConcedes_LosesAndTheMatchEndsForBoth()
    {
        var duel = await DealAsync();

        duel.Concede(Alice);

        var seenByBob = await duel.UpdateAsync(Bob);
        var seenByAlice = await duel.UpdateAsync(Alice);
        await duel.Completion;
        Assert.Equal(ConcededByAlice, seenByBob.Events);
        Assert.Equal(1, seenByBob.StateVersion);
        Assert.Equal(MatchPhase.Finished, seenByBob.View.Phase);
        Assert.Equal(0, seenByBob.View.Loser);
        Assert.Empty(seenByBob.AvailableActions);
        Assert.Equal(0, seenByAlice.View.Loser);
        Assert.False(duel.Rejoin(Alice));
    }

    [Fact]
    public async Task PlayerWhoIsAway_ConcedesWithoutReturningToTheSeat()
    {
        var duel = await DealAsync();
        duel.LoseConnection(Alice);
        await duel.StatusAsync(Bob);

        duel.Concede(Alice);

        Assert.Equal(ConcededByAlice, (await duel.UpdateAsync(Bob)).Events);
        await duel.Completion;
    }

    [Fact]
    public async Task PlayerWhoConcedesBeforeTheDeal_LosesAMatchTheOpponentIsShown()
    {
        var duel = DealBeforeThePlayersSit(AliceHand, BobHand, Stock);
        await duel.ReceiveAsync<MatchFound>(Bob, MessageType.MatchFound);

        duel.Concede(Alice);

        var dealt = await duel.ReceiveAsync<MatchSnapshot>(Bob, MessageType.MatchSnapshot);
        var end = await duel.UpdateAsync(Bob);
        Assert.Equal(MatchPhase.Attack, dealt.View.Phase);
        Assert.Equal(ConcededByAlice, end.Events);
        Assert.Equal(0, end.View.Loser);
    }

    [Fact]
    public async Task SecondConcession_ChangesNothing()
    {
        var duel = await DealAsync();
        var bothAreQueued = false;
        duel.Sending += (_, envelope) =>
        {
            if (envelope.Type == MessageType.CommandReply && !bothAreQueued)
            {
                bothAreQueued = true;
                duel.Concede(Alice);
                duel.Concede(Bob);
            }
        };

        duel.Send(Bob, MessageType.Take, new Take(0));

        await duel.ReplyAsync(Bob);
        Assert.Equal(ConcededByAlice, (await duel.UpdateAsync(Bob)).Events);
        await duel.Completion;
        Assert.True(duel.HasNoMessages(Bob));
    }

    private static async Task<HostedDuel> DealAsync()
    {
        var duel = Deal(AliceHand, BobHand, Stock);
        await duel.SnapshotAsync(Alice);
        await duel.SnapshotAsync(Bob);
        return duel;
    }
}
