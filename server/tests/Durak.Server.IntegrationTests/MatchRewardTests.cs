using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Durak.Server.IntegrationTests.Support.TestGrants;
using static Durak.Server.IntegrationTests.Support.TestPlayers;

namespace Durak.Server.IntegrationTests;

public sealed class MatchRewardTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static readonly Envelope QuickMatch = new(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TestServer.FreeTable)));

    [Fact]
    public async Task ConcededMatch_PaysTheOpponentAndMovesBothRatings()
    {
        using var server = new TestServer();
        var (alice, bob, match) = await StartMatchAsync(server);
        using var _1 = bob;

        await alice.SendAsync(Concede(match));

        Assert.Equal(new MatchEnded(match, -16, 0), await alice.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal(new MatchEnded(match, 16, 50), await bob.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        var alicesProfile = await alice.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        var bobsProfile = await bob.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        Assert.Equal((1000, 984, 1), (alicesProfile.Coins, alicesProfile.Rating, alicesProfile.Version));
        Assert.Equal((1050, 1016, 1), (bobsProfile.Coins, bobsProfile.Rating, bobsProfile.Version));
        alice.Dispose();
        var (aliceAgain, _, stored) = await server.ReceiveProfileAsync("alice");
        using var _2 = aliceAgain;
        Assert.Equal(alicesProfile, stored);
    }

    [Fact]
    public async Task Result_BringsTheWholeProfile()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        await SetCrystalsAsync(server, alice, 340);
        await using var database = server.OpenDatabase();
        await database.Players.ExecuteUpdateAsync(set => set.SetProperty(player => player.CardBack, LookId.OnyxBack).SetProperty(player => player.Felt, LookId.MossFelt));

        var rewards = await server.Matches.RecordAsync(await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost));

        var profile = Assert.Single(rewards).Profile;
        Assert.Equal((340, LookId.OnyxBack, LookId.MossFelt), (profile.Crystals, profile.CardBack, profile.Felt));
    }

    [Fact]
    public async Task ResultThatCannotBeStored_IsTriedAgain()
    {
        using var server = new TestServer(("Realtime:SilenceLimit", "01:00:00"));
        var (alice, bob, match) = await StartMatchAsync(server);
        using var _1 = alice;
        using var _2 = bob;
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        await alice.SendAsync(Concede(match));
        var ended = bob.ReceiveAsync<MatchEnded>(MessageType.MatchEnded);
        while (!ended.IsCompleted)
        {
            server.Time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(10);
        }

        Assert.Equal(new MatchEnded(match, 16, 50), await ended);
        Assert.Equal(1050, (await bob.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged)).Coins);
    }

    [Fact]
    public async Task ResultThatFailsHalfway_ChangesNothing()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var bob = await SignUpAsync(server, "bob");
        var result = await DealAsync(server, alice, SeatOutcome.Won, bob, SeatOutcome.Lost);
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => server.Matches.RecordAsync(result));

        Assert.Equal(PostgresErrorCodes.RaiseException, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Equal((1000, 1000, 0), await StandingAsync(server, bob));
        Assert.False(await database.Matches.AnyAsync(match => match.EndedAt != null));

        await server.Matches.RecordAsync(result);

        Assert.Equal((1050, 1016, 1), await StandingAsync(server, alice));
        Assert.Equal((1000, 984, 1), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task RepeatedResult_ChangesNothingAndIsAnsweredTheSame()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var bob = await SignUpAsync(server, "bob");
        var result = await DealAsync(server, alice, SeatOutcome.Won, bob, SeatOutcome.Lost);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => server.Matches.RecordAsync(result)));

        Assert.All(answers, rewards => Assert.Equal(
            [(alice, 16, 50, 1050), (bob, -16, 0, 1000)],
            rewards.Select(reward => (reward.Player, reward.RatingDelta, reward.Prize, reward.Profile.Coins)).OrderByDescending(reward => reward.RatingDelta)));
        Assert.Equal((1050, 1016, 1), await StandingAsync(server, alice));
        Assert.Equal((1000, 984, 1), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task ResultsOfOnePlayerAtTheSameTime_AllCount()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");

        var rewards = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await server.Matches.RecordAsync(await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost))));

        var ratingGained = rewards.Sum(reward => Assert.Single(reward).RatingDelta);
        Assert.Equal((1000 + (8 * 50), 1000 + ratingGained, 8), await StandingAsync(server, alice));
    }

    [Fact]
    public async Task NextMatch_IsDealtWhileTheResultIsStillBeingStored()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var bob = await SignUpAsync(server, "bob");
        var result = await DealAsync(server, alice, SeatOutcome.Won, bob, SeatOutcome.Lost);
        await using var database = server.OpenDatabase();
        await using var held = await HoldGrantsAsync(database);

        var recording = server.Matches.RecordAsync(result);
        await WaitUntilWritesAreHeldAsync(database, 1);

        await DealAsync(server, bob, SeatOutcome.Won, alice, SeatOutcome.Lost).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(recording.IsCompleted);
        await held.RollbackAsync();
        Assert.Equal(2, (await recording).Count);
    }

    [Fact]
    public async Task Draw_PaysNobodyAndMovesTheRatingsTogether()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var bob = await SignUpAsync(server, "bob");
        await SetRatingAsync(server, alice, 1400);

        await server.Matches.RecordAsync(await DealAsync(server, alice, SeatOutcome.Drawn, bob, SeatOutcome.Drawn));

        Assert.Equal((1000, 1387, 1), await StandingAsync(server, alice));
        Assert.Equal((1000, 1013, 1), await StandingAsync(server, bob));
    }

    [Fact]
    public async Task Bot_IsPlayedAgainstAtTheStartingRating()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        await SetRatingAsync(server, alice, 1400);

        await server.Matches.RecordAsync(await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost));

        Assert.Equal((1050, 1403, 1), await StandingAsync(server, alice));
    }

    [Fact]
    public async Task Result_IsStoredWithItsMatch()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var result = await DealAsync(server, alice, SeatOutcome.Lost, null, SeatOutcome.Won);

        await server.Matches.RecordAsync(result);

        await using var database = server.OpenDatabase();
        var match = await database.Matches.Include(row => row.Participants).SingleAsync();
        Assert.Equal((result.MatchId, result.EndedAt), (match.Id, match.EndedAt));
        Assert.Equal(
            [(0, alice.Value, SeatOutcome.Lost, -16), (1, null, SeatOutcome.Won, 16)],
            match.Participants.OrderBy(row => row.Seat).Select(row => (row.Seat, row.PlayerId, row.Outcome!.Value, row.RatingDelta!.Value)));
        Assert.False(await database.RewardGrants.AnyAsync());
    }

    [Fact]
    public async Task TakeBack_IsPaidForAndLoggedTogether()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = (await DealAsync(server, null, SeatOutcome.Won, alice, SeatOutcome.Lost)).MatchId;

        var profile = await server.Log.TryAppendTakeBackAsync(match, 1, 1, alice, 30, CancellationToken.None);

        Assert.Equal((970, 1000, 1), (profile?.Coins, profile?.Rating, profile?.Version));
        Assert.Equal((970, 1000, 1), await StandingAsync(server, alice));
        Assert.Equal([new StoredMove(1, new GameCommand.TakeBack())], await MovesAsync(server, alice));
        await using var database = server.OpenDatabase();
        var grant = await database.RewardGrants.SingleAsync();
        Assert.Equal((GrantSource.TakeBack, alice.Value, -30), (grant.SourceType, grant.PlayerId, grant.Coins));
    }

    [Fact]
    public async Task SeveralTakeBacksOfOneMatch_AreEachPaidFor()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = (await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost)).MatchId;

        await server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 30, CancellationToken.None);
        await server.Log.TryAppendTakeBackAsync(match, 2, 0, alice, 30, CancellationToken.None);

        Assert.Equal((940, 1000, 2), await StandingAsync(server, alice));
    }

    [Fact]
    public async Task TakeBackThePlayerCannotPay_IsNeitherLoggedNorPaidFor()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = (await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost)).MatchId;

        Assert.Null(await server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 1001, CancellationToken.None));

        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Empty(await MovesAsync(server, alice));
        Assert.Equal(0, (await server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 1000, CancellationToken.None))?.Coins);
    }

    [Fact]
    public async Task TakeBackOfAProcessThatLostTheMatch_CostsNothing()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = (await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost)).MatchId;
        Assert.True(await server.Log.TryTakeOverAsync(match, 1, CancellationToken.None));

        await Assert.ThrowsAsync<DbUpdateException>(() => server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 30, CancellationToken.None));

        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Empty(await MovesAsync(server, alice));
    }

    [Fact]
    public async Task TakeBackThatFailsHalfway_ChangesNothing()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");
        var match = (await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost)).MatchId;
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        await Assert.ThrowsAsync<DbUpdateException>(() => server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 30, CancellationToken.None));

        Assert.Equal((1000, 1000, 0), await StandingAsync(server, alice));
        Assert.Empty(await MovesAsync(server, alice));
        Assert.Equal(970, (await server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 30, CancellationToken.None))?.Coins);
    }

    [Fact]
    public async Task TakeBacksAtTheSameTime_NeverSpendMoreThanThePlayerHas()
    {
        using var server = new TestServer();
        var alice = await SignUpAsync(server, "alice");

        var profiles = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            var match = (await DealAsync(server, alice, SeatOutcome.Won, null, SeatOutcome.Lost)).MatchId;
            return await server.Log.TryAppendTakeBackAsync(match, 1, 0, alice, 300, CancellationToken.None);
        }));

        Assert.Equal([100, 400, 700], profiles.OfType<PlayerProfile>().Select(profile => profile.Coins).Order());
        Assert.Equal((100, 1000, 3), await StandingAsync(server, alice));
    }

    private static async Task<IReadOnlyList<StoredMove>> MovesAsync(TestServer server, PlayerId player)
    {
        var match = await server.Log.FindUnfinishedAsync(player, CancellationToken.None);
        Assert.NotNull(match);
        return match.Moves;
    }

    private static async Task<(TestClient Alice, TestClient Bob, Guid Match)> StartMatchAsync(TestServer server)
    {
        var (alice, _) = await server.SignInAsync("alice");
        var (bob, _) = await server.SignInAsync("bob");
        await alice.SendAsync(QuickMatch);
        await bob.SendAsync(QuickMatch);
        return (alice, bob, (await alice.ReceiveAsync<MatchFound>(MessageType.MatchFound)).MatchId);
    }

    private static Envelope Concede(Guid match)
    {
        return new Envelope(MessageType.Concede, 2, ProtocolSerializer.Serialize(new Concede(match)));
    }

    private static async Task<MatchResult> DealAsync(TestServer server, PlayerId? first, SeatOutcome firstOutcome, PlayerId? second, SeatOutcome secondOutcome)
    {
        var match = Guid.NewGuid();
        await server.Log.OpenAsync(new MatchHeader(match, new byte[SeededRandomSource.SeedLength], Start, [first, second], TestServer.FreeMatchTable), CancellationToken.None);
        return new MatchResult(match, Start.AddMinutes(5), [new SeatResult(first, firstOutcome), new SeatResult(second, secondOutcome)]);
    }
}
