using System.Net;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using static Durak.Server.IntegrationTests.Support.TestGrants;
using static Durak.Server.IntegrationTests.Support.TestPlayers;
using static Durak.Server.IntegrationTests.Support.TestShop;

namespace Durak.Server.IntegrationTests;

public sealed class ShopPurchaseTests
{
    [Theory]
    [InlineData(Currency.Coins, 700, 500)]
    [InlineData(Currency.Crystals, 1000, 200)]
    public async Task Look_IsPaidForInTheCurrencyOfItsOfferAndPutToUse(Currency currency, long coinsLeft, long crystalsLeft)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        await server.AddOfferAsync("felt_sale", currency, 300, look: LookId.NavyFelt);
        var (client, alice, before) = await SignInWithCrystalsAsync(server, "alice", 500);

        Assert.Equal(HttpStatusCode.NoContent, await BuyAsync(server, "alice", "felt_sale"));

        var changed = await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged);
        client.Dispose();
        var (again, _, after) = await server.ReceiveProfileAsync("alice");
        using var _1 = again;
        Assert.Equal(before with { Coins = coinsLeft, Crystals = crystalsLeft, Felt = LookId.NavyFelt, Version = before.Version + 1 }, changed);
        Assert.Equal(changed, after);
        Assert.Contains(LookId.NavyFelt, (await ReadShopAsync(server, "alice")).OwnedLooks);
        await using var database = server.OpenDatabase();
        var grant = await database.RewardGrants.SingleAsync();
        Assert.Equal((GrantSource.Purchase, "felt_sale", alice.Value), (grant.SourceType, grant.SourceId, grant.PlayerId));
        Assert.Equal((coinsLeft - 1000, crystalsLeft - 500), (grant.Coins, grant.Crystals));
    }

    [Fact]
    public async Task Look_IsNobodyElses()
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);
        await SignUpWithCoinsAsync(server, "alice", 1000);
        var bob = await SignUpWithCoinsAsync(server, "bob", 1000);

        await BuyAsync(server, "alice", "back_sale");

        Assert.DoesNotContain(LookId.OnyxBack, (await ReadShopAsync(server, "bob")).OwnedLooks);
        Assert.Equal((1000, LookId.EmeraldBack), await CoinsAndBackAsync(server, bob));
    }

    [Fact]
    public async Task RepeatForAnOwnedLook_CostsNothingAndChangesNothingAlsoAfterTheOfferHasClosed()
    {
        using var server = new TestServer();
        var closes = server.Time.GetUtcNow().AddSeconds(5);
        await server.ClearOffersAsync();
        await server.AddOfferAsync("back_sale", Currency.Coins, 300, look: LookId.OnyxBack, closesAt: closes);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);
        await BuyAsync(server, "alice", "back_sale");
        await UseAsync(server, "alice", LookId.EmeraldBack);
        var before = await ProfileAsync(server, alice);

        var whileOpen = await BuyAsync(server, "alice", "back_sale");
        server.Time.SetUtcNow(closes);
        var afterwards = await BuyAsync(server, "alice", "back_sale");

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (whileOpen, afterwards));
        Assert.Equal(before, await ProfileAsync(server, alice));
    }

    [Fact]
    public async Task OwnedLookInAnotherOffer_IsNotSoldAgain()
    {
        using var server = new TestServer();
        var closes = server.Time.GetUtcNow().AddSeconds(5);
        await server.ClearOffersAsync();
        await server.AddOfferAsync("back_onyx", Currency.Coins, 300, look: LookId.OnyxBack, closesAt: closes);
        await server.AddOfferAsync("back_sale", Currency.Coins, 200, look: LookId.OnyxBack, opensAt: closes);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);
        await BuyAsync(server, "alice", "back_onyx");
        server.Time.SetUtcNow(closes);

        Assert.Equal(HttpStatusCode.NoContent, await BuyAsync(server, "alice", "back_sale"));

        Assert.Equal(700, (await ProfileAsync(server, alice)).Coins);
    }

    [Theory]
    [InlineData(Currency.Coins)]
    [InlineData(Currency.Crystals)]
    public async Task PriceTheWalletDoesNotCover_IsRefused(Currency currency)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        await server.AddOfferAsync("back_sale", currency, 300, look: LookId.OnyxBack);
        var alice = await SignUpWithCoinsAsync(server, "alice", currency == Currency.Coins ? 299 : 1000);
        await SetCrystalsAsync(server, alice, currency == Currency.Crystals ? 299 : 1000);
        var before = await ProfileAsync(server, alice);

        Assert.Equal(HttpStatusCode.Conflict, await BuyAsync(server, "alice", "back_sale"));

        Assert.Equal(before, await ProfileAsync(server, alice));
        Assert.DoesNotContain(LookId.OnyxBack, (await ReadShopAsync(server, "alice")).OwnedLooks);
    }

    [Fact]
    public async Task LastCoins_BuyALook()
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);
        var alice = await SignUpWithCoinsAsync(server, "alice", 300);

        Assert.Equal(HttpStatusCode.NoContent, await BuyAsync(server, "alice", "back_sale"));

        Assert.Equal((0, LookId.OnyxBack), await CoinsAndBackAsync(server, alice));
    }

    [Theory]
    [InlineData("""{"offerId":"unknown"}""")]
    [InlineData("""{"offerId":"closed"}""")]
    [InlineData("""{"offerId":"opens_later"}""")]
    [InlineData("""{"offerId":"for_money"}""")]
    [InlineData("""{"offerId":"\u0000"}""")]
    [InlineData("{}")]
    public async Task OfferThatIsNotOpenForCoinsOrCrystals_IsNotFound(string purchase)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        var now = server.Time.GetUtcNow();
        await server.AddOfferAsync("closed", Currency.Coins, 1, look: LookId.OnyxBack, closesAt: now);
        await server.AddOfferAsync("opens_later", Currency.Coins, 1, look: LookId.FrostBack, opensAt: now.AddSeconds(1));
        await server.AddOfferAsync("for_money", Currency.Money, 1, crystals: 100);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);
        var before = await ProfileAsync(server, alice);

        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(server, "alice", HttpMethod.Post, "/v1/shop/purchases", purchase));

        Assert.Equal(before, await ProfileAsync(server, alice));
    }

    [Fact]
    public async Task PlayerWhoNeverSignedIn_CannotBuy()
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);

        Assert.Equal(HttpStatusCode.NotFound, await BuyAsync(server, "alice", "back_sale"));
    }

    [Fact]
    public async Task OnePurchaseSentSeveralTimesAtOnce_IsPaidForOnce()
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => BuyAsync(server, "alice", "back_sale")));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NoContent, answer));
        Assert.Equal((700, LookId.OnyxBack), await CoinsAndBackAsync(server, alice));
    }

    [Fact]
    public async Task PurchasesAtTheSameTime_NeverSpendMoreThanThePlayerHas()
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        LookId[] looks = [LookId.BurgundyBack, LookId.MidnightBack, LookId.WalnutBack, LookId.FrostBack, LookId.OnyxBack, LookId.WineFelt, LookId.NavyFelt, LookId.MossFelt];
        foreach (var look in looks)
        {
            await server.AddOfferAsync($"look_{(int)look}", Currency.Coins, 300, look: look);
        }

        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);

        var answers = await Task.WhenAll(looks.Select(look => BuyAsync(server, "alice", $"look_{(int)look}")));

        Assert.Equal((3, 5), (answers.Count(answer => answer == HttpStatusCode.NoContent), answers.Count(answer => answer == HttpStatusCode.Conflict)));
        Assert.Equal((100, 3), ((await ProfileAsync(server, alice)).Coins, (await ReadShopAsync(server, "alice")).OwnedLooks.Intersect(looks).Count()));
    }

    [Fact]
    public async Task PurchaseThatFailsHalfway_ChangesNothing()
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);
        await using var database = server.OpenDatabase();
        await FailTheFirstGrantAsync(database);

        Assert.Equal(HttpStatusCode.InternalServerError, await BuyAsync(server, "alice", "back_sale"));

        Assert.Equal((1000, LookId.EmeraldBack), await CoinsAndBackAsync(server, alice));
        Assert.DoesNotContain(LookId.OnyxBack, (await ReadShopAsync(server, "alice")).OwnedLooks);

        Assert.Equal(HttpStatusCode.NoContent, await BuyAsync(server, "alice", "back_sale"));

        Assert.Equal((700, LookId.OnyxBack), await CoinsAndBackAsync(server, alice));
    }

    [Fact]
    public async Task PurchaseDuringTheDeal_WaitsForTheEntryAndIsRefused()
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);
        var table = await server.AddTableAsync(800, 1500);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);
        await using var database = server.OpenDatabase();
        await using var held = await HoldGrantsAsync(database);

        var deal = server.Log.OpenAsync(
            new MatchHeader(Guid.NewGuid(), new byte[SeededRandomSource.SeedLength], DateTimeOffset.UnixEpoch, [alice, null], new MatchTable(table, TimeSpan.FromSeconds(30))),
            CancellationToken.None);
        await WaitUntilWritesAreHeldAsync(database, 1);
        var purchase = BuyAsync(server, "alice", "back_sale");
        await WaitUntilWritesAreHeldAsync(database, 2);
        await held.RollbackAsync();
        await deal;

        Assert.Equal(HttpStatusCode.Conflict, await purchase);
        Assert.Equal((200, LookId.EmeraldBack), await CoinsAndBackAsync(server, alice));
    }

    [Theory]
    [InlineData(LookId.OnyxBack, LookId.OnyxBack, LookId.NavyFelt)]
    [InlineData(LookId.EmeraldBack, LookId.EmeraldBack, LookId.NavyFelt)]
    [InlineData(LookId.GreenFelt, LookId.FrostBack, LookId.GreenFelt)]
    public async Task ChosenLook_ReplacesTheOneOfItsKind(LookId chosen, LookId cardBack, LookId felt)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        await server.AddOfferAsync("onyx", Currency.Coins, 10, look: LookId.OnyxBack);
        await server.AddOfferAsync("frost", Currency.Coins, 10, look: LookId.FrostBack);
        await server.AddOfferAsync("navy", Currency.Coins, 10, look: LookId.NavyFelt);
        await SignUpWithCoinsAsync(server, "alice", 1000);
        await BuyAsync(server, "alice", "onyx");
        await BuyAsync(server, "alice", "frost");
        await BuyAsync(server, "alice", "navy");
        var (client, _, before) = await server.ReceiveProfileAsync("alice");
        using var _1 = client;

        Assert.Equal(HttpStatusCode.NoContent, await UseAsync(server, "alice", chosen));

        Assert.Equal((LookId.FrostBack, LookId.NavyFelt), (before.CardBack, before.Felt));
        Assert.Equal(before with { CardBack = cardBack, Felt = felt, Version = before.Version + 1 }, await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged));
    }

    [Theory]
    [InlineData(LookId.OnyxBack)]
    [InlineData((LookId)99)]
    [InlineData((LookId)(-1))]
    public async Task LookThePlayerDoesNotOwn_IsRefused(LookId look)
    {
        using var server = new TestServer();
        await SetUpOfferAsync(server, 300);
        var alice = await SignUpWithCoinsAsync(server, "alice", 1000);
        await SignUpWithCoinsAsync(server, "bob", 1000);
        await BuyAsync(server, "bob", "back_sale");
        var before = await ProfileAsync(server, alice);

        Assert.Equal(HttpStatusCode.BadRequest, await UseAsync(server, "alice", look));

        Assert.Equal(before, await ProfileAsync(server, alice));
    }

    private static async Task SetUpOfferAsync(TestServer server, long price)
    {
        await server.ClearOffersAsync();
        await server.AddOfferAsync("back_sale", Currency.Coins, price, look: LookId.OnyxBack);
    }

    private static async Task<PlayerId> SignUpWithCoinsAsync(TestServer server, string uid, long coins)
    {
        var (client, id) = await server.SignInAsync(uid);
        client.Dispose();
        var player = new PlayerId(id);
        await SetCoinsAsync(server, player, coins);
        return player;
    }

    private static async Task<(TestClient Client, PlayerId Player, ProfileChanged Profile)> SignInWithCrystalsAsync(TestServer server, string uid, long crystals)
    {
        var player = await SignUpWithCoinsAsync(server, uid, 1000);
        await SetCrystalsAsync(server, player, crystals);
        var (client, _, profile) = await server.ReceiveProfileAsync(uid);
        return (client, player, profile);
    }

    private static async Task<(long Coins, LookId CardBack)> CoinsAndBackAsync(TestServer server, PlayerId player)
    {
        var profile = await ProfileAsync(server, player);
        return (profile.Coins, profile.CardBack);
    }
}
