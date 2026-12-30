using System.Net.Http.Headers;
using System.Net.Http.Json;
using Durak.Contracts;

namespace Durak.Server.IntegrationTests.Support;

internal static class TestCatalog
{
    public static async Task<TablesResponse> ReadCatalogAsync(TestServer server)
    {
        using var response = await RequestCatalogAsync(server);
        var catalog = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<TablesResponse>();
        Assert.NotNull(catalog);
        return catalog;
    }

    public static async Task<HttpResponseMessage> RequestCatalogAsync(TestServer server)
    {
        using var http = server.CreateHttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.Tokens.Issue("alice"));
        return await http.GetAsync(new Uri("/v1/tables", UriKind.Relative));
    }
}
