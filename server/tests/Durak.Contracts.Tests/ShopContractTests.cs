using System.Text.Json;

namespace Durak.Contracts.Tests;

public sealed class ShopContractTests
{
    private const string AgreedResponse =
        """{"offers":[{"id":"crystals_550","currency":2,"price":499,"crystals":550,"look":null},{"id":"back_frost","currency":1,"price":100,"crystals":null,"look":4},{"id":"felt_navy","currency":0,"price":5000000000,"crystals":null,"look":102}],"ownedLooks":[0,100,2]}""";

    private static readonly JsonSerializerOptions AspNetCoreOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ShopResponse_MatchesTheAgreedJson()
    {
        var response = new ShopResponse(
        [
            new ShopOffer("crystals_550", Currency.Money, Price: 499, Crystals: 550, Look: null),
            new ShopOffer("back_frost", Currency.Crystals, Price: 100, Crystals: null, LookId.FrostBack),
            new ShopOffer("felt_navy", Currency.Coins, Price: 5_000_000_000, Crystals: null, LookId.NavyFelt),
        ],
        [LookId.EmeraldBack, LookId.GreenFelt, LookId.MidnightBack]);

        Assert.Equal(AgreedResponse, JsonSerializer.Serialize(response, AspNetCoreOptions));
    }

    [Fact]
    public void Requests_ReadTheAgreedJson()
    {
        Assert.Equal(new ShopPurchase("back_frost"), Read<ShopPurchase>("""{"offerId":"back_frost"}"""));
        Assert.Equal(new ChosenLook(LookId.NavyFelt), Read<ChosenLook>("""{"look":102}"""));
        Assert.Equal(new StorePayment(PaymentStore.Test, "a proof"), Read<StorePayment>("""{"store":0,"proof":"a proof"}"""));
        Assert.Equal(
            new TestPayment(Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), "crystals_550", Guid.Parse("ffeeddcc-bbaa-9988-7766-554433221100")),
            Read<TestPayment>("""{"transactionId":"00112233-4455-6677-8899-aabbccddeeff","offerId":"crystals_550","playerId":"ffeeddcc-bbaa-9988-7766-554433221100"}"""));
    }

    [Theory]
    [MemberData(nameof(EveryLook))]
    public void KindOf_FollowsTheNameOfTheLook(LookId look)
    {
        var named = look.ToString().EndsWith("Felt", StringComparison.Ordinal) ? LookKind.Felt : LookKind.CardBack;

        Assert.Equal(named, LookRules.KindOf(look));
    }

    public static TheoryData<LookId> EveryLook() => new(Enum.GetValues<LookId>());

    private static T? Read<T>(string json) => JsonSerializer.Deserialize<T>(json, AspNetCoreOptions);
}
