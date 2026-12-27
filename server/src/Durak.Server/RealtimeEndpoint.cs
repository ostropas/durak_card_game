using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using MessagePack;
using Microsoft.Extensions.Options;

namespace Durak.Server;

internal sealed partial class RealtimeEndpoint(
    PlayerConnections connections,
    MatchRegistry matches,
    Matchmaker matchmaker,
    IdTokenVerifier verifier,
    IOptions<RealtimeOptions> options,
    TimeProvider time,
    IHostApplicationLifetime lifetime,
    ILogger<RealtimeEndpoint> logger)
{
    private readonly RealtimeOptions _options = options.Value;

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var connection = new PlayerConnection(socket, _options, time, context.RequestAborted);
        await using var stopping = lifetime.ApplicationStopping.Register(() => connection.Close(WebSocketCloseStatus.EndpointUnavailable));
        var writing = connection.WriteAsync();
        try
        {
            if (await AuthenticateAsync(connection, context.RequestAborted) is { } player)
            {
                await ServeAsync(player, connection);
            }
        }
        finally
        {
            connection.Close(WebSocketCloseStatus.NormalClosure);
            using var limit = new CancellationTokenSource(_options.SilenceLimit, time);
            await using var abort = limit.Token.Register(socket.Abort);
            await connection.ReceiveAsync(_options.SilenceLimit);
            await writing;
        }
    }

    private async Task<PlayerId?> AuthenticateAsync(PlayerConnection connection, CancellationToken aborted)
    {
        if (await connection.ReceiveAsync(_options.HelloDeadline) is not { } envelope)
        {
            return null;
        }

        if (ReadHello(envelope) is not { } hello)
        {
            connection.Close(WebSocketCloseStatus.InvalidPayloadData);
            return null;
        }

        if (hello.ProtocolVersion < _options.MinProtocolVersion)
        {
            var refusal = ProtocolSerializer.Serialize(new UpdateRequired(_options.MinProtocolVersion));
            connection.Send(new Envelope(MessageType.UpdateRequired, envelope.RequestId, refusal));
            connection.Close(WebSocketCloseStatus.PolicyViolation);
            return null;
        }

        using var limit = new CancellationTokenSource(_options.HelloDeadline, time);
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, aborted);
        if (!await verifier.LoadKeysAsync(ended.Token))
        {
            connection.Close(WebSocketCloseStatus.InternalServerError);
            return null;
        }

        if (await verifier.VerifyAsync(hello.IdToken) is not { } player)
        {
            connection.Close(WebSocketCloseStatus.PolicyViolation);
            return null;
        }

        var welcome = ProtocolSerializer.Serialize(new Welcome(player.Value, matches.FindMatch(player)));
        connection.Send(new Envelope(MessageType.Welcome, envelope.RequestId, welcome));
        return player;
    }

    private async Task ServeAsync(PlayerId player, PlayerConnection connection)
    {
        connections.Add(player, connection);
        LogConnected(player.Value);
        try
        {
            while (await connection.ReceiveAsync(_options.SilenceLimit) is { } envelope)
            {
                try
                {
                    Handle(player, connection, envelope);
                }
                catch (MessagePackSerializationException)
                {
                    connection.Close(WebSocketCloseStatus.InvalidPayloadData);
                }
            }
        }
        finally
        {
            matchmaker.Leave(connection);
            connections.Remove(player, connection);
            matches.Disconnect(new Participant(player, connection));
            LogDisconnected(player.Value);
        }
    }

    private void Handle(PlayerId player, PlayerConnection connection, Envelope envelope)
    {
        switch (envelope.Type)
        {
            case MessageType.Ping:
                connection.Send(new Envelope(MessageType.Pong, envelope.RequestId, []));
                break;

            case MessageType.QueueJoin:
                _ = ProtocolSerializer.Deserialize<QueueJoin>(envelope.Payload);
                matchmaker.Join(player, connection);
                break;

            case MessageType.QueueLeave:
                matchmaker.Leave(connection);
                matches.Leave(new Participant(player, connection));
                break;

            case MessageType.TableReady:
                var ready = ProtocolSerializer.Deserialize<TableReady>(envelope.Payload);
                matches.TakeSeat(new Participant(player, connection), ready.MatchId);
                break;

            case MessageType.Concede:
                var conceded = ProtocolSerializer.Deserialize<Concede>(envelope.Payload);
                matches.Concede(player, conceded.MatchId);
                break;

            default:
                matches.Execute(player, MatchCommand.Read(envelope));
                break;
        }
    }

    [LoggerMessage(LogLevel.Information, "Player {PlayerId} connected")]
    private partial void LogConnected(Guid playerId);

    [LoggerMessage(LogLevel.Information, "Player {PlayerId} disconnected")]
    private partial void LogDisconnected(Guid playerId);

    private static Hello? ReadHello(Envelope envelope)
    {
        if (envelope.Type != MessageType.Hello)
        {
            return null;
        }

        try
        {
            return ProtocolSerializer.Deserialize<Hello>(envelope.Payload);
        }
        catch (MessagePackSerializationException)
        {
            return null;
        }
    }
}
