using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Matches;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;

namespace Durak.Server.IntegrationTests.Support;

internal sealed class TestServer : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly OpenRequests _requests = new();

    public TestServer(params (string Key, string Value)[] settings)
        : this(null, settings)
    {
    }

    public TestServer(BaseConfigurationManager? signingKeys, params (string Key, string Value)[] settings)
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseUrls("http://127.0.0.1:0");
            host.UseSetting("Firebase:ProjectId", IdTokens.ProjectId);
            foreach (var (key, value) in settings)
            {
                host.UseSetting(key, value);
            }

            host.ConfigureServices(services => services
                .AddSingleton<BaseConfigurationManager>(signingKeys ?? Tokens.PublicKeys)
                .AddSingleton<TimeProvider>(Time)
                .AddSingleton<IStartupFilter>(_requests));
        });
        _factory.UseKestrel();
        _factory.StartServer();
    }

    public IdTokens Tokens { get; } = new();

    public FakeTimeProvider Time { get; } = new();

    public IPlayerMessenger Messenger => _factory.Services.GetRequiredService<IPlayerMessenger>();

    public bool HasOpenRequests => _requests.Count > 0;

    public Uri Address => _factory.ClientOptions.BaseAddress;

    public HttpClient CreateHttpClient()
    {
        return _factory.CreateClient();
    }

    public void Stop()
    {
        _factory.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
    }

    public async Task<TestClient> ConnectAsync()
    {
        var socket = new ClientWebSocket();
        await socket.ConnectAsync(new UriBuilder(Address) { Scheme = "ws", Path = "/ws" }.Uri, CancellationToken.None);
        return new TestClient(socket);
    }

    public async Task<(TestClient Client, Guid PlayerId)> SignInAsync(string uid)
    {
        var (client, welcome) = await ReceiveWelcomeAsync(uid);
        return (client, welcome.PlayerId);
    }

    public async Task<(TestClient Client, Welcome Welcome)> ReceiveWelcomeAsync(string uid)
    {
        var client = await ConnectAsync();
        await client.SendHelloAsync(Tokens.Issue(uid));
        var welcome = await client.ReceiveAsync();
        Assert.Equal(MessageType.Welcome, welcome.Type);
        return (client, ProtocolSerializer.Deserialize<Welcome>(welcome.Payload));
    }

    public void Dispose()
    {
        _factory.Dispose();
        Tokens.Dispose();
    }
}
