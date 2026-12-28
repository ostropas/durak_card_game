using Durak.Contracts;
using Durak.Matches.Tests.Support;
using static Durak.Matches.Tests.Support.HostedDuel;

namespace Durak.Matches.Tests;

public sealed class MatchResultTests
{
    private const string AliceHand = "6♥ 9♥ 10♥ K♥ 6♦ 9♦";
    private const string BobHand = "7♥ 8♥ J♥ Q♥ 7♦ 8♦";

    [Fact]
    public async Task ConcededMatch_IsWonByTheOpponent()
    {
        var duel = Deal(AliceHand, BobHand);
        await duel.SnapshotAsync(Alice);
        var dealtAt = duel.Time.GetUtcNow();
        duel.Time.Advance(TimeSpan.FromSeconds(3));

        duel.Concede(Alice);

        var result = await duel.Completion;
        Assert.Equal(MatchId, result.MatchId);
        Assert.Equal((dealtAt, dealtAt + TimeSpan.FromSeconds(3)), (result.StartedAt, result.EndedAt));
        Assert.Equal([new SeatResult(Alice, SeatOutcome.Lost), new SeatResult(Bob, SeatOutcome.Won)], result.Seats);
    }

    [Fact]
    public async Task Bot_IsASeatWithoutAPlayer()
    {
        var duel = Deal(AliceHand, BobHand, bots: Bob);

        duel.Concede(Alice);

        Assert.Equal([new SeatResult(Alice, SeatOutcome.Lost), new SeatResult(null, SeatOutcome.Won)], (await duel.Completion).Seats);
    }

    [Fact]
    public async Task HandsThatEmptyInTheSameTrick_AreADrawForBoth()
    {
        var duel = Deal(AliceHand, BobHand);
        var version = 0;
        PlayBeatenTrick(Alice, "6♥", Bob, "7♥");
        PlayBeatenTrick(Bob, "8♥", Alice, "9♥");
        PlayBeatenTrick(Alice, "10♥", Bob, "J♥");
        PlayBeatenTrick(Bob, "Q♥", Alice, "K♥");
        PlayBeatenTrick(Alice, "6♦", Bob, "7♦");
        PlayBeatenTrick(Bob, "8♦", Alice, "9♦");

        Assert.Equal([new SeatResult(Alice, SeatOutcome.Drawn), new SeatResult(Bob, SeatOutcome.Drawn)], (await duel.Completion).Seats);

        void PlayBeatenTrick(Domain.PlayerId attacker, string attack, Domain.PlayerId defender, string defense)
        {
            duel.Send(attacker, MessageType.Attack, new Attack(version++, Card(attack)));
            duel.Send(defender, MessageType.Defend, new Defend(version++, Card(attack), Card(defense)));
            duel.Send(attacker, MessageType.Done, new Done(version++));
        }
    }
}
