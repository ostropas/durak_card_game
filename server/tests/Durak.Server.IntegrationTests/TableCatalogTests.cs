using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Durak.Contracts;
using Durak.Domain;
using Durak.Persistence;
using Durak.Server.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Durak.Server.IntegrationTests;

public sealed class TableCatalogTests
{
    [Fact]
    public async Task NewDatabase_HasAFreeTableForEveryone()
    {
        using var server = new TestServer();

        Assert.Contains(await ReadCatalogAsync(server), table => table is { Entry: 0, MinRating: null });
    }

    [Fact]
    public async Task Catalog_HoldsTheTablesOpenNowFromTheLowestEntry()
    {
        using var server = new TestServer();
        await ClearCatalogAsync(server);
        var now = server.Time.GetUtcNow();
        var hour = TimeSpan.FromHours(1);
        var dear = await server.AddTableAsync(700, 1300, minRating: 9000);
        var opensLater = await server.AddTableAsync(300, 500, opensAt: now + hour);
        var closesLater = await server.AddTableAsync(200, 300, opensAt: now, closesAt: now + hour);
        await server.AddTableAsync(0, 40, closesAt: now);
        var free = await server.AddTableAsync(0, 60);

        var before = await ReadCatalogAsync(server);
        server.Time.Advance(hour);
        var after = await ReadCatalogAsync(server);

        Assert.Equal([new CatalogTable(free, 0, 60, null), new CatalogTable(closesLater, 200, 300, null), new CatalogTable(dear, 700, 1300, 9000)], before);
        Assert.Equal([free, opensLater, dear], after.Select(table => table.Id));
    }

    [Fact]
    public async Task RequestWithoutAToken_IsRefused()
    {
        using var server = new TestServer();
        using var http = server.CreateHttpClient();

        using var response = await http.GetAsync(new Uri("/v1/tables", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("expired")]
    [InlineData("another project")]
    [InlineData("another issuer")]
    [InlineData("foreign key")]
    [InlineData("public key as a secret")]
    [InlineData("unsigned")]
    public async Task RequestWithABadToken_IsRefused(string kind)
    {
        using var server = new TestServer();
        using var http = server.CreateHttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.Tokens.IssueBad(kind, "alice"));

        using var response = await http.GetAsync(new Uri("/v1/tables", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnavailableKeys_AreNotBlamedOnTheToken()
    {
        using var server = new TestServer(new KeyServer(() => throw new IOException()).Keys);

        using var response = await RequestCatalogAsync(server);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task KeysThatDoNotArrive_KeepNoRequestWaitingPastTheDeadline()
    {
        var google = new KeyServer(() => new TaskCompletionSource<string>().Task);
        using var server = new TestServer(google.Keys);
        var request = RequestCatalogAsync(server);
        await google.Asked.WaitAsync(TimeSpan.FromSeconds(10));

        server.Time.Advance(TimeSpan.FromSeconds(10));

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData(100, 101)]
    [InlineData(100, 199)]
    [InlineData(0, 1)]
    public async Task StakeWithinTheRules_IsStored(long entry, long prize)
    {
        using var server = new TestServer();

        var table = await server.AddTableAsync(entry, prize);

        Assert.Contains(new CatalogTable(table, entry, prize, null), await ReadCatalogAsync(server));
    }

    [Theory]
    [InlineData(100, 200, 30, 1)]
    [InlineData(100, 100, 30, 1)]
    [InlineData(0, 0, 30, 1)]
    [InlineData(-1, 50, 30, 1)]
    [InlineData(100, 180, 0, 1)]
    [InlineData(100, 180, 30, 0)]
    public async Task RowOutsideTheRules_IsRefusedByTheDatabase(long entry, long prize, int turnSeconds, int openMinutes)
    {
        using var server = new TestServer();
        var now = server.Time.GetUtcNow();

        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => server.AddTableAsync(entry, prize, turnSeconds: turnSeconds, opensAt: now, closesAt: now.AddMinutes(openMinutes)));

        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    [Fact]
    public async Task TableThatWasPlayedAt_CannotBeDeleted()
    {
        using var server = new TestServer();
        var table = await server.AddTableAsync(0, 60);
        var alice = await TestPlayers.SignUpAsync(server, "alice");
        await server.Log.OpenAsync(new Matches.MatchHeader(Guid.NewGuid(), [1, 2, 3], DateTimeOffset.UnixEpoch, [alice, null], new Matches.MatchTable(table, TimeSpan.FromSeconds(30))), CancellationToken.None);
        await using var database = server.OpenDatabase();

        await Assert.ThrowsAsync<PostgresException>(() => database.Tables.Where(row => row.Id == table).ExecuteDeleteAsync());

        Assert.Equal(1, await database.Matches.CountAsync());
    }

    [Fact]
    public async Task MatchFromBeforeTheTables_GoesOnAtTheFreeTable()
    {
        Guid alice;
        Guid bob;
        using (var anywhere = new TestServer())
        {
            var (first, aliceId) = await anywhere.SignInAsync("alice");
            var (second, bobId) = await anywhere.SignInAsync("bob");
            (alice, bob) = (aliceId, bobId);
            first.Dispose();
            second.Dispose();
        }

        var connection = TestDatabase.NewConnection();
        var match = Guid.NewGuid();
        await using (var before = Open(connection))
        {
            await before.GetService<IMigrator>().MigrateAsync("MatchTakeover");
            await before.Database.ExecuteSqlAsync($"""
                INSERT INTO players (id, firebase_uid, nickname, created_at) VALUES ({alice}, 'alice', 'Alice', now()), ({bob}, 'bob', 'Bob', now());
                INSERT INTO wallets (player_id, coins) VALUES ({alice}, 300), ({bob}, 300);
                INSERT INTO player_stats (player_id, rating) VALUES ({alice}, 1000), ({bob}, 1000);
                INSERT INTO matches (id, seed, started_at, rules_version) VALUES ({match}, {new byte[SeededRandomSource.SeedLength]}, now(), {DurakGame.RulesVersion});
                INSERT INTO match_participants (match_id, seat, player_id) VALUES ({match}, 0, {alice}), ({match}, 1, {bob});
                """);
        }

        using var server = new TestServer((TestServer.DatabaseSetting, connection));
        var (alicesPhone, welcome) = await server.ReceiveWelcomeAsync("alice");
        using var _1 = alicesPhone;
        var (bobsPhone, _) = await server.SignInAsync("bob");
        using var _2 = bobsPhone;
        await alicesPhone.SendAsync(new Envelope(MessageType.QueueJoin, 1, ProtocolSerializer.Serialize(new QueueJoin(TableId: null))));
        var found = await alicesPhone.ReceiveAsync<MatchFound>(MessageType.MatchFound);
        await bobsPhone.SendAsync(new Envelope(MessageType.Concede, 1, ProtocolSerializer.Serialize(new Concede(match))));

        Assert.Equal(match, welcome.ActiveMatchId);
        Assert.Equal((match, TestServer.FreeTable), (found.MatchId, found.TableId));
        Assert.Equal(new MatchEnded(match, 16, 50), await alicesPhone.ReceiveAsync<MatchEnded>(MessageType.MatchEnded));
        Assert.Equal(350, (await alicesPhone.ReceiveAsync<ProfileChanged>(MessageType.ProfileChanged)).Coins);
    }

    [Fact]
    public async Task MatchDealtByThePreviousRevision_IsAtTheFreeTable()
    {
        await using var database = Open(TestDatabase.NewConnection());
        await database.Database.MigrateAsync();

        await database.Database.ExecuteSqlAsync($"INSERT INTO matches (id, seed, started_at, rules_version) VALUES ({Guid.NewGuid()}, '', now(), 1)");

        var match = await database.Matches.SingleAsync();
        Assert.Equal((TestServer.FreeTable, 0, 50), (match.TableId, match.Entry, match.Prize));
    }

    private static DurakDbContext Open(string connection)
    {
        return new DurakDbContext(new DbContextOptionsBuilder<DurakDbContext>().UseNpgsql(connection).UseSnakeCaseNamingConvention().Options);
    }

    private static async Task ClearCatalogAsync(TestServer server)
    {
        await using var database = server.OpenDatabase();
        await database.Tables.ExecuteDeleteAsync();
    }

    private static async Task<CatalogTable[]> ReadCatalogAsync(TestServer server)
    {
        using var response = await RequestCatalogAsync(server);
        var catalog = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<TablesResponse>();
        Assert.NotNull(catalog);
        return catalog.Tables;
    }

    private static async Task<HttpResponseMessage> RequestCatalogAsync(TestServer server)
    {
        using var http = server.CreateHttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.Tokens.Issue("alice"));
        return await http.GetAsync(new Uri("/v1/tables", UriKind.Relative));
    }
}
