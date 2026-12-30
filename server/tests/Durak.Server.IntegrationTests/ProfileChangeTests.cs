using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Durak.Contracts;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Durak.Server.IntegrationTests;

public sealed class ProfileChangeTests
{
    private const string AlicesChoice = """{"nickname":"Alice","avatar":3}""";

    [Fact]
    public async Task ChosenProfile_ComesBackAtOnceAndAtTheNextSignIn()
    {
        using var server = new TestServer();
        var (client, _, before) = await server.ReceiveProfileAsync("alice");

        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(server, "alice", AlicesChoice));

        var changed = await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        client.Dispose();
        var (again, _, after) = await server.ReceiveProfileAsync("alice");
        using var _1 = again;
        Assert.Equal(before with { Nickname = "Alice", Avatar = AvatarId.Dancer, Version = before.Version + 1 }, changed);
        Assert.Equal(changed, after);
    }

    [Fact]
    public async Task ChosenProfile_IsNobodyElses()
    {
        using var server = new TestServer();
        var (alice, _) = await server.SignInAsync("alice");
        var (bob, _, before) = await server.ReceiveProfileAsync("bob");
        using var _1 = alice;
        bob.Dispose();

        await ChooseAsync(server, "alice", AlicesChoice);

        var (bobAgain, _, after) = await server.ReceiveProfileAsync("bob");
        using var _2 = bobAgain;
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Opponent_SeesTheChosenProfile()
    {
        using var server = new TestServer();
        var (alice, _) = await server.SignInAsync("alice");
        var (bob, _, bobsProfile) = await server.ReceiveProfileAsync("bob");
        using var _1 = alice;
        using var _2 = bob;
        await ChooseAsync(server, "alice", AlicesChoice);
        await alice.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);

        await alice.SendAsync(Join());
        await bob.SendAsync(Join());

        var found = await bob.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        Assert.Contains(new MatchSeat(IsBot: false, new PublicProfile("Alice", AvatarId.Dancer)), found.Seats);
        Assert.Contains(new MatchSeat(IsBot: false, new PublicProfile(bobsProfile.Nickname, bobsProfile.Avatar)), found.Seats);
    }

    [Theory]
    [InlineData("""{"nickname":"Al","avatar":3}""")]
    [InlineData("""{"avatar":3}""")]
    [InlineData("""{"nickname":"Alice","avatar":-1}""")]
    [InlineData("""{"nickname":"Alice","avatar":1000}""")]
    [InlineData("null")]
    public async Task ChoiceOutsideTheRules_IsRefusedAndNotStored(string choice)
    {
        using var server = new TestServer();
        var (client, _, before) = await server.ReceiveProfileAsync("alice");
        client.Dispose();

        Assert.Equal(HttpStatusCode.BadRequest, await ChooseAsync(server, "alice", choice));

        var (again, _, after) = await server.ReceiveProfileAsync("alice");
        using var _1 = again;
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task PlayerWhoNeverSignedIn_HasNoProfileToChange()
    {
        using var server = new TestServer();

        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(server, "alice", AlicesChoice));
    }

    [Fact]
    public async Task ChoiceWithoutAToken_IsRefused()
    {
        using var server = new TestServer();
        using var http = server.CreateHttpClient();
        using var body = Json(AlicesChoice);

        using var response = await http.PutAsync(new Uri("/v1/profile", UriKind.Relative), body);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PlayerCreatedByThePreviousRevision_HasTheFirstAvatarAndTheLooksOfEveryone()
    {
        await using var database = new DurakDbContext(new DbContextOptionsBuilder<DurakDbContext>().UseNpgsql(TestDatabase.NewConnection()).UseSnakeCaseNamingConvention().Options);
        await database.Database.MigrateAsync();

        var alice = Guid.NewGuid();
        await database.Database.ExecuteSqlAsync($"""
            INSERT INTO players (id, firebase_uid, nickname, created_at) VALUES ({alice}, 'alice', 'Alice', now());
            INSERT INTO wallets (player_id, coins) VALUES ({alice}, 1000);
            INSERT INTO reward_grants (source_type, source_id, player_id, coins, granted_at) VALUES ('Match', 'a match', {alice}, 50, now());
            """);

        var player = await database.Players.Include(row => row.Wallet).SingleAsync();
        Assert.Equal((AvatarId.Gentleman, LookId.EmeraldBack, LookId.GreenFelt), (player.Avatar, player.CardBack, player.Felt));
        Assert.Equal((0, 0), (player.Wallet.Crystals, (await database.RewardGrants.SingleAsync()).Crystals));
    }

    private static Envelope Join()
    {
        return new Envelope(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TestServer.FreeTable)));
    }

    private static async Task<HttpStatusCode> ChooseAsync(TestServer server, string uid, string choice)
    {
        using var http = server.CreateHttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.Tokens.Issue(uid));
        using var body = Json(choice);
        using var response = await http.PutAsync(new Uri("/v1/profile", UriKind.Relative), body);
        return response.StatusCode;
    }

    private static StringContent Json(string body)
    {
        return new StringContent(body, Encoding.UTF8, "application/json");
    }
}
