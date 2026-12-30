using System.Text.Json;

namespace Durak.Contracts.Tests;

public sealed class TablesResponseTests
{
    private const string AgreedJson =
        """{"tables":[{"id":2,"entry":0,"prize":50,"minRating":null},{"id":5,"entry":5000000000,"prize":9000000000,"minRating":1100}],"events":[{"id":12,"theme":3,"table":{"id":2,"entry":0,"prize":100,"minRating":null},"usualPrize":50,"turnSeconds":30,"remainingSeconds":2520},{"id":9,"theme":2,"table":{"id":7,"entry":200,"prize":380,"minRating":null},"usualPrize":null,"turnSeconds":10,"remainingSeconds":18000}]}""";

    private static readonly JsonSerializerOptions AspNetCoreResponseOptions = new(JsonSerializerDefaults.Web);

    private static readonly TablesResponse Response = new(
    [
        new CatalogTable(Id: 2, Entry: 0, Prize: 50, MinRating: null),
        new CatalogTable(Id: 5, Entry: 5_000_000_000, Prize: 9_000_000_000, MinRating: 1100),
    ],
    [
        new CatalogEvent(Id: 12, EventTheme.HappyHour, new CatalogTable(Id: 2, Entry: 0, Prize: 100, MinRating: null), UsualPrize: 50, TurnSeconds: 30, RemainingSeconds: 2520),
        new CatalogEvent(Id: 9, EventTheme.Blitz, new CatalogTable(Id: 7, Entry: 200, Prize: 380, MinRating: null), UsualPrize: null, TurnSeconds: 10, RemainingSeconds: 18000),
    ]);

    [Fact]
    public void TablesResponse_MatchesTheAgreedJson()
    {
        Assert.Equal(AgreedJson, JsonSerializer.Serialize(Response, AspNetCoreResponseOptions));
        var read = JsonSerializer.Deserialize<TablesResponse>(AgreedJson, AspNetCoreResponseOptions)!;
        Assert.Equal(Response.Tables, read.Tables);
        Assert.Equal(Response.Events, read.Events);
    }
}
