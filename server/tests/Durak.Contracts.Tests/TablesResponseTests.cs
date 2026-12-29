using System.Text.Json;

namespace Durak.Contracts.Tests;

public sealed class TablesResponseTests
{
    private const string AgreedJson =
        """{"tables":[{"id":2,"entry":0,"prize":50,"minRating":null},{"id":5,"entry":5000000000,"prize":9000000000,"minRating":1100}]}""";

    private static readonly JsonSerializerOptions AspNetCoreResponseOptions = new(JsonSerializerDefaults.Web);

    private static readonly TablesResponse Response = new(
    [
        new CatalogTable(Id: 2, Entry: 0, Prize: 50, MinRating: null),
        new CatalogTable(Id: 5, Entry: 5_000_000_000, Prize: 9_000_000_000, MinRating: 1100),
    ]);

    [Fact]
    public void TablesResponse_MatchesTheAgreedJson()
    {
        Assert.Equal(AgreedJson, JsonSerializer.Serialize(Response, AspNetCoreResponseOptions));
        Assert.Equal(Response.Tables, JsonSerializer.Deserialize<TablesResponse>(AgreedJson, AspNetCoreResponseOptions)!.Tables);
    }
}
