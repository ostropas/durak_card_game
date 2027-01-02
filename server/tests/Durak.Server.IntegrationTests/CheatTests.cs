using System.Net;
using System.Text.Json;
using Durak.Contracts;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using static Durak.Server.IntegrationTests.Support.TestShop;

namespace Durak.Server.IntegrationTests;

public sealed class CheatTests
{
    private static readonly (string Key, string Value) Allowed = ("Cheats:Enabled", "true");

    [Fact]
    public async Task Cheat_ComesBackAtOnceAndAtTheNextSignIn()
    {
        using var server = new TestServer(Allowed);
        var (client, welcome, before) = await server.ReceiveProfileAsync("alice");

        Assert.Equal(HttpStatusCode.NoContent, await CheatAsync(server, "alice", new Cheat(Guid.NewGuid(), Coins: 300, Crystals: 20, Rating: 1450)));

        var changed = await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        client.Dispose();
        var (again, _, after) = await server.ReceiveProfileAsync("alice");
        using var _1 = again;
        Assert.Equal(before with { Coins = before.Coins + 300, Crystals = before.Crystals + 20, Rating = 1450, Version = before.Version + 1 }, changed);
        Assert.Equal(changed, after);
        await using var database = server.OpenDatabase();
        var grant = await database.RewardGrants.SingleAsync();
        Assert.Equal((GrantSource.Cheat, welcome.PlayerId, 300, 20), (grant.SourceType, grant.PlayerId, grant.Coins, grant.Crystals));
    }

    [Fact]
    public async Task CheatWithoutARating_KeepsTheCurrentOne()
    {
        using var server = new TestServer(Allowed);
        var (client, _, _) = await server.ReceiveProfileAsync("alice");
        client.Dispose();
        await CheatAsync(server, "alice", new Cheat(Guid.NewGuid(), Rating: 1450));

        await CheatAsync(server, "alice", new Cheat(Guid.NewGuid(), Coins: 1));

        Assert.Equal(1450, (await ReadProfileAsync(server, "alice")).Rating);
    }

    [Fact]
    public async Task CheatSentSeveralTimesAtOnce_AddsOnce()
    {
        using var server = new TestServer(Allowed);
        var before = await ReadProfileAsync(server, "alice");
        var cheat = new Cheat(Guid.NewGuid(), Coins: 300);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CheatAsync(server, "alice", cheat)));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NoContent, answer));
        Assert.Equal(before.Coins + 300, (await ReadProfileAsync(server, "alice")).Coins);
        await CheatAsync(server, "alice", cheat with { Id = Guid.NewGuid() });
        Assert.Equal(before.Coins + 600, (await ReadProfileAsync(server, "alice")).Coins);
    }

    [Theory]
    [InlineData(-1, 0, null)]
    [InlineData(0, -1, null)]
    [InlineData(0, 0, -1)]
    public async Task NegativeNumber_IsRefused(int coins, int crystals, int? rating)
    {
        using var server = new TestServer(Allowed);
        var before = await ReadProfileAsync(server, "alice");

        Assert.Equal(HttpStatusCode.BadRequest, await CheatAsync(server, "alice", new Cheat(Guid.NewGuid(), coins, crystals, rating)));

        Assert.Equal(before, await ReadProfileAsync(server, "alice"));
    }

    [Fact]
    public async Task ServerWithTheSettingsOfTheCloud_HasNoCheats()
    {
        using var server = new TestServer(("environment", "Production"));
        var before = await ReadProfileAsync(server, "alice");

        Assert.Equal(HttpStatusCode.NotFound, await CheatAsync(server, "alice", new Cheat(Guid.NewGuid(), Coins: 300)));

        Assert.Equal(before, await ReadProfileAsync(server, "alice"));
    }

    private static Task<HttpStatusCode> CheatAsync(TestServer server, string uid, Cheat cheat)
    {
        return SendAsync(server, uid, HttpMethod.Post, "/v1/cheats", JsonSerializer.Serialize(cheat, JsonSerializerOptions.Web));
    }

    private static async Task<ProfileChanged> ReadProfileAsync(TestServer server, string uid)
    {
        var (client, _, profile) = await server.ReceiveProfileAsync(uid);
        client.Dispose();
        return profile;
    }
}
