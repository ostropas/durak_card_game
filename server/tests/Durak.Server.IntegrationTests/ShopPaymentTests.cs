using System.Net;
using Durak.Contracts;
using Durak.Domain;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Durak.Server.IntegrationTests.Support.TestGrants;
using static Durak.Server.IntegrationTests.Support.TestPlayers;
using static Durak.Server.IntegrationTests.Support.TestShop;

namespace Durak.Server.IntegrationTests;

public sealed class ShopPaymentTests
{
    private const string Pack = "pack_of_70";

    [Fact]
    public async Task Payment_BringsTheCrystalsOfItsOffer()
    {
        using var server = await StartAsync();
        var (client, playerId, before) = await SignInAsync(server, "alice");
        var payment = new TestPayment(Guid.NewGuid(), Pack, playerId);

        Assert.Equal(HttpStatusCode.NoContent, await PayAsync(server, "alice", payment));

        var changed = await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        client.Dispose();
        var (again, _, after) = await server.ReceiveProfileAsync("alice");
        using var _1 = again;
        Assert.Equal(before with { Crystals = 70, Version = before.Version + 1 }, changed);
        Assert.Equal(changed, after);
        await using var database = server.OpenDatabase();
        var stored = await database.Payments.SingleAsync();
        Assert.Equal((PaymentStore.Test, payment.TransactionId.ToString(), playerId, Pack), (stored.Store, stored.TransactionId, stored.PlayerId, stored.OfferId));
        var grant = await database.RewardGrants.SingleAsync();
        Assert.Equal((GrantSource.Payment, playerId, 0, 70), (grant.SourceType, grant.PlayerId, grant.Coins, grant.Crystals));
    }

    [Fact]
    public async Task PaymentSentByAnotherPlayer_GoesToTheOneWhoPaid()
    {
        using var server = await StartAsync();
        var (alice, aliceId, before) = await SignInAsync(server, "alice");
        using var _1 = alice;
        var (bob, bobId, _) = await SignInAsync(server, "bob");
        using var _2 = bob;

        Assert.Equal(HttpStatusCode.NoContent, await PayAsync(server, "bob", new TestPayment(Guid.NewGuid(), Pack, aliceId)));

        Assert.Equal(before with { Crystals = 70, Version = before.Version + 1 }, await alice.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged));
        Assert.Equal(0, (await ProfileAsync(server, new PlayerId(bobId))).Crystals);
    }

    [Fact]
    public async Task PaymentSentAgain_PaysOnce()
    {
        using var server = await StartAsync();
        var (client, playerId, _) = await SignInAsync(server, "alice");
        client.Dispose();
        var payment = new TestPayment(Guid.NewGuid(), Pack, playerId);
        await PayAsync(server, "alice", payment);

        Assert.Equal(HttpStatusCode.NoContent, await PayAsync(server, "alice", payment));
        Assert.Equal(70, (await ProfileAsync(server, new PlayerId(playerId))).Crystals);

        Assert.Equal(HttpStatusCode.NoContent, await PayAsync(server, "alice", payment with { TransactionId = Guid.NewGuid() }));
        Assert.Equal(140, (await ProfileAsync(server, new PlayerId(playerId))).Crystals);
    }

    [Fact]
    public async Task PaymentSentSeveralTimesAtOnce_PaysOnePlayerOnce()
    {
        using var server = await StartAsync();
        var (alice, aliceId, _) = await SignInAsync(server, "alice");
        alice.Dispose();
        var (bob, bobId, _) = await SignInAsync(server, "bob");
        bob.Dispose();
        var transaction = Guid.NewGuid();

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => PayAsync(server, "alice", new TestPayment(transaction, Pack, index % 2 == 0 ? aliceId : bobId))));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NoContent, answer));
        var (alices, bobs) = (await ProfileAsync(server, new PlayerId(aliceId)), await ProfileAsync(server, new PlayerId(bobId)));
        Assert.Equal((70, 1), (alices.Crystals + bobs.Crystals, alices.Version + bobs.Version));
    }

    [Fact]
    public async Task OfferThatClosedMeanwhile_IsStillPaidOut()
    {
        using var server = await StartAsync();
        var (client, playerId, _) = await SignInAsync(server, "alice");
        client.Dispose();
        await using var database = server.OpenDatabase();
        await database.Offers.ExecuteUpdateAsync(set => set.SetProperty(offer => offer.ClosesAt, server.Time.GetUtcNow()));

        Assert.Equal(HttpStatusCode.NoContent, await PayAsync(server, "alice", new TestPayment(Guid.NewGuid(), Pack, playerId)));

        Assert.Empty((await ReadShopAsync(server, "alice")).Offers);
        Assert.Equal(70, (await ProfileAsync(server, new PlayerId(playerId))).Crystals);
    }

    [Fact]
    public async Task PaymentThatFailsHalfway_IsPaidOutByTheNextTry()
    {
        using var server = await StartAsync();
        var (client, playerId, _) = await SignInAsync(server, "alice");
        client.Dispose();
        var payment = new TestPayment(Guid.NewGuid(), Pack, playerId);
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        Assert.Equal(HttpStatusCode.InternalServerError, await PayAsync(server, "alice", payment));
        Assert.Equal(0, (await ProfileAsync(server, new PlayerId(playerId))).Crystals);

        Assert.Equal(HttpStatusCode.NoContent, await PayAsync(server, "alice", payment));
        Assert.Equal(70, (await ProfileAsync(server, new PlayerId(playerId))).Crystals);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"offerId":"pack_of_70","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"pack_of_70"}""")]
    [InlineData("""{"transactionId":"a transaction","offerId":"pack_of_70","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":null,"playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"\u0000","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"\ud800","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"unknown","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"for_coins","playerId":"PLAYER"}""")]
    [InlineData("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"pack_of_70","playerId":"ffeeddcc-bbaa-9988-7766-554433221100"}""")]
    public async Task ProofThatNamesNoPayment_IsRefused(string proof)
    {
        using var server = await StartAsync();
        await server.AddOfferAsync("for_coins", Currency.Coins, 1, look: LookId.OnyxBack);
        var (client, playerId, _) = await SignInAsync(server, "alice");
        client.Dispose();
        var before = await ProfileAsync(server, new PlayerId(playerId));

        Assert.Equal(HttpStatusCode.BadRequest, await PayAsync(server, "alice", proof.Replace("PLAYER", playerId.ToString(), StringComparison.Ordinal)));

        Assert.Equal(before, await ProfileAsync(server, new PlayerId(playerId)));
        await using var database = server.OpenDatabase();
        Assert.False(await database.Payments.AnyAsync());
    }

    [Fact]
    public async Task PaymentWithoutAProof_IsRefused()
    {
        using var server = await StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(server, "alice", HttpMethod.Post, "/v1/shop/payments", """{"store":0}"""));
    }

    [Theory]
    [InlineData(PaymentStore.Test, "false")]
    [InlineData((PaymentStore)1000, "true")]
    public async Task StoreTheServerDoesNotAccept_IsRefused(PaymentStore store, string testStore)
    {
        using var server = await StartAsync(("Payments:Stores:Test", testStore));
        var (client, playerId, _) = await SignInAsync(server, "alice");
        client.Dispose();
        var proof = $$"""{"transactionId":"{{Guid.NewGuid()}}","offerId":"{{Pack}}","playerId":"{{playerId}}"}""";

        Assert.Equal(HttpStatusCode.BadRequest, await PayAsync(server, "alice", proof, store));

        Assert.Equal(0, (await ProfileAsync(server, new PlayerId(playerId))).Crystals);
    }

    [Fact]
    public async Task OfferThatWasPaidFor_CannotBeDeleted()
    {
        using var server = await StartAsync();
        var (client, playerId, _) = await SignInAsync(server, "alice");
        client.Dispose();
        await PayAsync(server, "alice", new TestPayment(Guid.NewGuid(), Pack, playerId));

        await Assert.ThrowsAsync<PostgresException>(server.ClearOffersAsync);
    }

    private static async Task<TestServer> StartAsync(params (string Key, string Value)[] settings)
    {
        var server = new TestServer(settings);
        await server.ClearOffersAsync();
        await server.AddOfferAsync(Pack, Currency.Money, 99, crystals: 70);
        return server;
    }

    private static async Task<(TestClient Client, Guid PlayerId, ProfileChanged Profile)> SignInAsync(TestServer server, string uid)
    {
        var (client, welcome, profile) = await server.ReceiveProfileAsync(uid);
        return (client, welcome.PlayerId, profile);
    }
}
