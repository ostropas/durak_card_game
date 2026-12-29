using System.Net;
using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Server.IntegrationTests.Support;

namespace Durak.Server.IntegrationTests;

public sealed class SignInTests
{
    [Fact]
    public async Task ValidToken_IsWelcomedAsAnAnswerToTheHello()
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();

        await client.SendHelloAsync(server.Tokens.Issue("alice"), requestId: 42);

        var welcome = await client.ReceiveAsync();
        Assert.Equal(MessageType.Welcome, welcome.Type);
        Assert.Equal(42u, welcome.RequestId);
    }

    [Fact]
    public async Task PlayerId_BelongsToTheFirebaseUser()
    {
        using var server = new TestServer();

        var (first, alice) = await server.SignInAsync("alice");
        var (second, aliceAgain) = await server.SignInAsync("alice");
        var (third, bob) = await server.SignInAsync("bob");

        Assert.Equal(alice, aliceAgain);
        Assert.NotEqual(alice, bob);
        first.Dispose();
        second.Dispose();
        third.Dispose();
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("expired")]
    [InlineData("another project")]
    [InlineData("another issuer")]
    [InlineData("foreign key")]
    [InlineData("public key as a secret")]
    [InlineData("unsigned")]
    public async Task BadToken_IsRefused(string kind)
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();
        var token = kind switch
        {
            "garbage" => "not-a-token",
            "expired" => server.Tokens.Issue("alice", expiresIn: TimeSpan.FromMinutes(-10)),
            "another project" => server.Tokens.Issue("alice", audience: "another-project"),
            "another issuer" => server.Tokens.Issue("alice", issuer: "https://securetoken.google.com/another-project"),
            "foreign key" => server.Tokens.IssueWithForeignKey("alice"),
            "public key as a secret" => server.Tokens.IssueSignedWithThePublicKey("alice"),
            "unsigned" => IdTokens.IssueUnsigned("alice"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        await client.SendHelloAsync(token);

        Assert.Equal(WebSocketCloseStatus.PolicyViolation, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task UnavailableKeys_AreNotBlamedOnTheToken()
    {
        using var server = new TestServer(new KeyServer(() => throw new IOException()).Keys);
        using var client = await server.ConnectAsync();

        await client.SendHelloAsync(server.Tokens.Issue("alice"));

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task KeysThatDoNotArrive_KeepNobodyWaitingPastTheDeadline()
    {
        var google = new KeyServer(() => new TaskCompletionSource<string>().Task);
        using var server = new TestServer(google.Keys);
        using var client = await server.ConnectAsync();
        await client.SendHelloAsync(server.Tokens.Issue("alice"));
        await google.Asked.WaitAsync(TimeSpan.FromSeconds(10));

        server.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(WebSocketCloseStatus.InternalServerError, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task OldClient_IsToldTheVersionItNeeds()
    {
        using var server = new TestServer(("Realtime:MinProtocolVersion", "5"));
        using var client = await server.ConnectAsync();

        await client.SendHelloAsync(server.Tokens.Issue("alice"), protocolVersion: 4);

        var refusal = await client.ReceiveAsync();
        Assert.Equal(MessageType.UpdateRequired, refusal.Type);
        Assert.Equal(new UpdateRequired(5), ProtocolSerializer.Deserialize<UpdateRequired>(refusal.Payload));
        Assert.Equal(WebSocketCloseStatus.PolicyViolation, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task ClientFromBeforeTheTransfer_IsToldToUpdate()
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();

        await client.SendHelloAsync(server.Tokens.Issue("alice"), protocolVersion: 1);

        var refusal = await client.ReceiveAsync();
        Assert.Equal(MessageType.UpdateRequired, refusal.Type);
        Assert.Equal(new UpdateRequired(2), ProtocolSerializer.Deserialize<UpdateRequired>(refusal.Payload));
    }

    [Fact]
    public async Task AnythingBeforeTheHello_ClosesTheConnection()
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();

        await client.SendAsync(new Envelope(MessageType.Ping, 1, []));

        Assert.Equal(WebSocketCloseStatus.InvalidPayloadData, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task HelloThatIsNotAHello_ClosesTheConnection()
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();

        await client.SendAsync(new Envelope(MessageType.Hello, 1, [0xC0]));

        Assert.Equal(WebSocketCloseStatus.InvalidPayloadData, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task HelloWithoutAToken_IsRefused()
    {
        using var server = new TestServer();
        using var client = await server.ConnectAsync();

        await client.SendHelloAsync(null!);

        Assert.Equal(WebSocketCloseStatus.PolicyViolation, await client.ReceiveCloseAsync());
    }

    [Fact]
    public async Task PlainRequest_IsRejected()
    {
        using var server = new TestServer();
        using var http = server.CreateHttpClient();

        using var response = await http.GetAsync(new Uri("/ws", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
