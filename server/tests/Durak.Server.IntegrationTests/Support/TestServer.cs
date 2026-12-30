using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;

namespace Durak.Server.IntegrationTests.Support;

internal sealed class TestServer : IDisposable
{
    public const string DatabaseSetting = "ConnectionStrings:Durak";

    public const int FreeTable = 1;

    public static readonly MatchTable FreeMatchTable = new(FreeTable, TimeSpan.FromSeconds(30));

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
            host.UseSetting(DatabaseSetting, DatabaseConnection);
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

    public string DatabaseConnection { get; } = TestDatabase.NewConnection();

    public PlayerStore Players => _factory.Services.GetRequiredService<PlayerStore>();

    public ShopStore Shop => _factory.Services.GetRequiredService<ShopStore>();

    public MatchStore Matches => _factory.Services.GetRequiredService<MatchStore>();

    public IMatchLog Log => _factory.Services.GetRequiredService<IMatchLog>();

    public IPlayerMessenger Messenger => _factory.Services.GetRequiredService<IPlayerMessenger>();

    public bool HasOpenRequests => _requests.Count > 0;

    public Uri Address => _factory.ClientOptions.BaseAddress;

    public HttpClient CreateHttpClient()
    {
        return _factory.CreateClient();
    }

    public DurakDbContext OpenDatabase()
    {
        return _factory.Services.GetRequiredService<IDbContextFactory<DurakDbContext>>().CreateDbContext();
    }

    public async Task<int> AddTableAsync(long entry, long prize, int? minRating = null, int turnSeconds = 30, DateTimeOffset? opensAt = null, DateTimeOffset? closesAt = null, bool eventOnly = false)
    {
        await using var database = OpenDatabase();
        var id = await database.Tables.MaxAsync(table => (int?)table.Id) + 1 ?? 1;
        database.Tables.Add(new Table { Id = id, Entry = entry, Prize = prize, MinRating = minRating, TurnSeconds = turnSeconds, OpensAt = opensAt, ClosesAt = closesAt, EventOnly = eventOnly });
        await database.SaveChangesAsync();
        return id;
    }

    public async Task<int> AddEventAsync(int table, DateTimeOffset startsAt, DateTimeOffset endsAt, long? boostPrize = null, EventTheme theme = EventTheme.Special)
    {
        await using var database = OpenDatabase();
        var added = new ScheduledEvent { Theme = theme, TableId = table, StartsAt = startsAt, EndsAt = endsAt, BoostPrize = boostPrize };
        database.Events.Add(added);
        await database.SaveChangesAsync();
        return added.Id;
    }

    public async Task AddOfferAsync(
        string id,
        Currency currency,
        long price,
        int? crystals = null,
        LookId? look = null,
        int position = 1,
        DateTimeOffset? opensAt = null,
        DateTimeOffset? closesAt = null)
    {
        await using var database = OpenDatabase();
        database.Offers.Add(new Offer { Id = id, Currency = currency, Price = price, Crystals = crystals, Look = look, Position = position, OpensAt = opensAt, ClosesAt = closesAt });
        await database.SaveChangesAsync();
    }

    public async Task ClearOffersAsync()
    {
        await using var database = OpenDatabase();
        await database.Offers.ExecuteDeleteAsync();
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
        var (client, welcome, _) = await ReceiveProfileAsync(uid);
        return (client, welcome);
    }

    public async Task<(TestClient Client, Welcome Welcome, ProfileChanged Profile)> ReceiveProfileAsync(string uid)
    {
        var client = await ConnectAsync();
        await client.SendHelloAsync(Tokens.Issue(uid));
        var welcome = await client.ReceiveAsync();
        Assert.Equal(MessageType.Welcome, welcome.Type);
        return (client, ProtocolSerializer.Deserialize<Welcome>(welcome.Payload), await client.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged));
    }

    public void Dispose()
    {
        _factory.Dispose();
        Tokens.Dispose();
    }
}
