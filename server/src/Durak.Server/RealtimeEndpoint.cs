using System.Net.WebSockets;
using Durak.Contracts;
using Durak.Domain;
using Durak.Matches;
using Durak.Persistence;
using MessagePack;
using Microsoft.Extensions.Options;

namespace Durak.Server;

internal sealed partial class RealtimeEndpoint(
    PlayerConnections connections,
    MatchRegistry matches,
    Matchmaker matchmaker,
    IdTokenVerifier verifier,
    PlayerStore players,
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
        if (!await verifier.LoadKeysAsync(limit.Token, aborted))
        {
            connection.Close(WebSocketCloseStatus.InternalServerError);
            return null;
        }

        if (await verifier.VerifyAsync(hello.IdToken) is not { } player)
        {
            connection.Close(WebSocketCloseStatus.PolicyViolation);
            return null;
        }

        if (await SignInAsync(player, limit.Token, aborted) is not { } profile)
        {
            connection.Close(WebSocketCloseStatus.InternalServerError);
            return null;
        }

        var welcome = ProtocolSerializer.Serialize(new Welcome(player.Id.Value, matches.FindMatch(player.Id)));
        connection.Send(new Envelope(MessageType.Welcome, envelope.RequestId, welcome));
        var changed = ProtocolSerializer.Serialize(new ProfileChanged(profile.Nickname, profile.Coins, profile.Rating));
        connection.Send(new Envelope(MessageType.ProfileChanged, 0, changed));
        return player.Id;
    }

    private async Task<PlayerProfile?> SignInAsync(VerifiedPlayer player, CancellationToken deadline, CancellationToken aborted)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(deadline, aborted);
        try
        {
            return await players.SignInAsync(player.Id, player.FirebaseUid, ended.Token);
        }
        catch (Exception) when (aborted.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            LogNoProfile(exception, player.Id.Value);
            return null;
        }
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

    [LoggerMessage(LogLevel.Error, "The profile of player {PlayerId} is not available")]
    private partial void LogNoProfile(Exception exception, Guid playerId);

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
