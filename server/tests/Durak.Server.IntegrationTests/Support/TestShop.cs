using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Durak.Contracts;

namespace Durak.Server.IntegrationTests.Support;

internal static class TestShop
{
    public static async Task<ShopResponse> ReadShopAsync(TestServer server, string uid)
    {
        using var http = server.CreateHttpClient();
        http.DefaultRequestHeaders.Authorization = Token(server, uid);
        var shop = await http.GetFromJsonAsync<ShopResponse>(new Uri("/v1/shop", UriKind.Relative));
        Assert.NotNull(shop);
        return shop;
    }

    public static Task<HttpStatusCode> BuyAsync(TestServer server, string uid, string offer)
    {
        return SendAsync(server, uid, HttpMethod.Post, "/v1/shop/purchases", JsonSerializer.Serialize(new ShopPurchase(offer), JsonSerializerOptions.Web));
    }

    public static Task<HttpStatusCode> UseAsync(TestServer server, string uid, LookId look)
    {
        return SendAsync(server, uid, HttpMethod.Put, "/v1/looks", JsonSerializer.Serialize(new ChosenLook(look), JsonSerializerOptions.Web));
    }

    public static Task<HttpStatusCode> PayAsync(TestServer server, string uid, TestPayment payment)
    {
        return PayAsync(server, uid, JsonSerializer.Serialize(payment, JsonSerializerOptions.Web));
    }

    public static Task<HttpStatusCode> PayAsync(TestServer server, string uid, string proof, PaymentStore store = PaymentStore.Test)
    {
        return SendAsync(server, uid, HttpMethod.Post, "/v1/shop/payments", JsonSerializer.Serialize(new StorePayment(store, proof), JsonSerializerOptions.Web));
    }

    public static async Task<HttpStatusCode> SendAsync(TestServer server, string uid, HttpMethod method, string path, string body)
    {
        using var http = server.CreateHttpClient();
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Authorization = Token(server, uid);
        using var response = await http.SendAsync(request);
        return response.StatusCode;
    }

    private static AuthenticationHeaderValue Token(TestServer server, string uid)
    {
        return new AuthenticationHeaderValue("Bearer", server.Tokens.Issue(uid));
    }
}
