using System.Net;
using System.Text;
using Durak.Contracts;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Durak.Server.IntegrationTests.Support.TestShop;

namespace Durak.Server.IntegrationTests;

public sealed class ShopCatalogTests
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    [Fact]
    public async Task NewShop_SellsEveryLookThePlayersDoNotHaveAndCrystalsForMoney()
    {
        using var server = new TestServer();

        var shop = await ReadShopAsync(server, "alice");

        Assert.Equal(Enum.GetValues<LookId>().Except(shop.OwnedLooks), shop.Offers.Select(offer => offer.Look).OfType<LookId>().Order());
        Assert.Contains(shop.Offers, offer => offer is { Currency: Currency.Money, Crystals: not null });
    }

    [Fact]
    public async Task Shop_HoldsTheOffersOpenNowInTheOrderOfTheirPositions()
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        var now = server.Time.GetUtcNow();
        await server.AddOfferAsync("last", Currency.Money, 499, crystals: 550, position: 9);
        await server.AddOfferAsync("opens.later", Currency.Coins, 700, look: LookId.NavyFelt, position: 2, opensAt: now + Hour);
        await server.AddOfferAsync("closes_later", Currency.Crystals, 80, look: LookId.FrostBack, position: 3, opensAt: now, closesAt: now + Hour);
        await server.AddOfferAsync("closed", Currency.Coins, 60, look: LookId.OnyxBack, position: 4, closesAt: now);
        await server.AddOfferAsync("first", Currency.Coins, 5_000_000_000, look: LookId.MossFelt, position: 1);

        var before = (await ReadShopAsync(server, "alice")).Offers;
        server.Time.Advance(Hour);
        var after = (await ReadShopAsync(server, "alice")).Offers;

        Assert.Equal(
            [
                new ShopOffer("first", Currency.Coins, 5_000_000_000, null, LookId.MossFelt),
                new ShopOffer("closes_later", Currency.Crystals, 80, null, LookId.FrostBack),
                new ShopOffer("last", Currency.Money, 499, 550, null),
            ],
            before);
        Assert.Equal(["first", "opens.later", "last"], after.Select(offer => offer.Id));
    }

    [Fact]
    public async Task Player_OwnsTheLooksOfEveryoneWithoutHavingSignedIn()
    {
        using var server = new TestServer();

        Assert.Equal([LookId.EmeraldBack, LookId.GreenFelt], (await ReadShopAsync(server, "alice")).OwnedLooks);
    }

    [Theory]
    [InlineData("GET", "/v1/shop")]
    [InlineData("POST", "/v1/shop/purchases")]
    [InlineData("POST", "/v1/shop/payments")]
    [InlineData("PUT", "/v1/looks")]
    public async Task RequestWithoutAToken_IsRefused(string method, string path)
    {
        using var server = new TestServer();
        using var http = server.CreateHttpClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        request.Content = method == "GET" ? null : new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("nothing", Currency.Coins, 100, null, null)]
    [InlineData("a_bundle", Currency.Money, 100, 50, LookId.OnyxBack)]
    [InlineData("a_look_for_money", Currency.Money, 100, null, LookId.OnyxBack)]
    [InlineData("crystals_for_coins", Currency.Coins, 100, 50, null)]
    [InlineData("crystals_for_crystals", Currency.Crystals, 100, 50, null)]
    [InlineData("a_gift", Currency.Coins, 0, null, LookId.OnyxBack)]
    [InlineData("a_gift", Currency.Money, 0, 50, null)]
    [InlineData("no_crystals", Currency.Money, 100, 0, null)]
    [InlineData("a_back_of_everyone", Currency.Coins, 100, null, LookId.EmeraldBack)]
    [InlineData("a_felt_of_everyone", Currency.Coins, 100, null, LookId.GreenFelt)]
    [InlineData("unknown_look", Currency.Coins, 100, null, (LookId)1000)]
    [InlineData("unknown_currency", (Currency)1000, 100, null, LookId.OnyxBack)]
    [InlineData("Capitals", Currency.Coins, 100, null, LookId.OnyxBack)]
    [InlineData("a-dash", Currency.Coins, 100, null, LookId.OnyxBack)]
    [InlineData("é", Currency.Coins, 100, null, LookId.OnyxBack)]
    [InlineData("a_line\n", Currency.Coins, 100, null, LookId.OnyxBack)]
    [InlineData("_first", Currency.Coins, 100, null, LookId.OnyxBack)]
    [InlineData(".first", Currency.Coins, 100, null, LookId.OnyxBack)]
    [InlineData("", Currency.Coins, 100, null, LookId.OnyxBack)]
    public async Task OfferOutsideTheRules_IsRefusedByTheDatabase(string id, Currency currency, long price, int? crystals, LookId? look)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();

        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => server.AddOfferAsync(id, currency, price, crystals, look));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task OfferThatDoesNotCloseAfterItOpens_IsRefusedByTheDatabase(int minutes)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        var now = server.Time.GetUtcNow();

        await AssertRefusedAsync(
            PostgresErrorCodes.CheckViolation,
            () => server.AddOfferAsync("back_onyx", Currency.Coins, 100, look: LookId.OnyxBack, opensAt: now, closesAt: now.AddMinutes(minutes)));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, 61)]
    [InlineData(119, null)]
    [InlineData(70, 110)]
    public async Task OfferOfALookThatIsOnSaleThen_IsRefusedByTheDatabase(int? opensIn, int? closesIn)
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        var now = server.Time.GetUtcNow();
        await server.AddOfferAsync("back_onyx", Currency.Coins, 100, look: LookId.OnyxBack, opensAt: now.AddMinutes(60), closesAt: now.AddMinutes(120));

        await AssertRefusedAsync(
            PostgresErrorCodes.ExclusionViolation,
            () => server.AddOfferAsync("back_onyx_sale", Currency.Coins, 80, look: LookId.OnyxBack, opensAt: now + Minutes(opensIn), closesAt: now + Minutes(closesIn)));
    }

    [Fact]
    public async Task SecondOfferOfALookWithoutAWindow_IsRefusedByTheDatabase()
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        await server.AddOfferAsync("back_onyx", Currency.Coins, 100, look: LookId.OnyxBack);

        await AssertRefusedAsync(PostgresErrorCodes.ExclusionViolation, () => server.AddOfferAsync("back_onyx_sale", Currency.Crystals, 80, look: LookId.OnyxBack));
    }

    [Fact]
    public async Task OffersOfOneLookBackToBack_FollowEachOther()
    {
        using var server = new TestServer();
        await server.ClearOffersAsync();
        var now = server.Time.GetUtcNow();
        await server.AddOfferAsync("usual", Currency.Coins, 100, look: LookId.OnyxBack, closesAt: now + Hour);
        await server.AddOfferAsync("sale", Currency.Coins, 80, look: LookId.OnyxBack, opensAt: now + Hour);

        var before = await ReadShopAsync(server, "alice");
        server.Time.Advance(Hour);
        var after = await ReadShopAsync(server, "alice");

        Assert.Equal(("usual", "sale"), (Assert.Single(before.Offers).Id, Assert.Single(after.Offers).Id));
    }

    private static TimeSpan? Minutes(int? count)
    {
        return count is { } minutes ? TimeSpan.FromMinutes(minutes) : null;
    }

    private static async Task AssertRefusedAsync(string sqlState, Func<Task> write)
    {
        var failure = await Assert.ThrowsAsync<DbUpdateException>(write);
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }
}
