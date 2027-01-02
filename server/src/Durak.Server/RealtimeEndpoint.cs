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
                await ServeAsync(player, connection, context.RequestAborted);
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

        if (await ReadAsync(player.Id, ended => SignInAsync(player, ended), limit.Token, aborted) is not { } welcome)
        {
            connection.Close(WebSocketCloseStatus.InternalServerError);
            return null;
        }

        connection.Send(new Envelope(MessageType.Welcome, envelope.RequestId, ProtocolSerializer.Serialize(welcome)));
        return player.Id;
    }

    private async Task<Welcome?> SignInAsync(VerifiedPlayer player, CancellationToken cancellationToken)
    {
        await players.SignInAsync(player.Id, player.FirebaseUid, cancellationToken);
        await matches.RestoreAsync(player.Id, cancellationToken);
        var isNewcomer = await players.IsNewcomerAsync(player.Id, cancellationToken);
        return new Welcome(player.Id.Value, matches.FindMatch(player.Id), isNewcomer, matches.IsInTutorial(player.Id));
    }

    private async Task<T?> ReadAsync<T>(PlayerId player, Func<CancellationToken, Task<T?>> read, CancellationToken deadline, CancellationToken aborted)
        where T : class
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(deadline, aborted);
        try
        {
            return await read(ended.Token);
        }
        catch (Exception) when (aborted.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception exception)
        {
            LogNoProfile(exception, player.Value);
            return null;
        }
    }

    private async Task ServeAsync(PlayerId player, PlayerConnection connection, CancellationToken aborted)
    {
        connections.Add(player, connection);
        LogConnected(player.Value);
        try
        {
            await SendProfileAsync(player, connection, aborted);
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

    // Read again now that the player's messages come here: a match result stored since the sign-in went to the earlier connection.
    private async Task SendProfileAsync(PlayerId player, PlayerConnection connection, CancellationToken aborted)
    {
        using var limit = new CancellationTokenSource(_options.HelloDeadline, time);
        if (await ReadAsync(player, ended => players.FindProfileAsync(player, ended), limit.Token, aborted) is { } profile)
        {
            connection.Send(profile.ToEnvelope());
        }
        else
        {
            connection.Close(WebSocketCloseStatus.InternalServerError);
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
                var join = ProtocolSerializer.Deserialize<QueueJoin>(envelope.Payload);
                _ = JoinAsync(player, connection, envelope.RequestId, join);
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

    private async Task JoinAsync(PlayerId player, PlayerConnection connection, uint requestId, QueueJoin join)
    {
        using var limit = new CancellationTokenSource(_options.HelloDeadline, time);
        try
        {
            if (await matchmaker.JoinAsync(player, connection, join.TableId, join.WantsTutorial, limit.Token) is { } reason)
            {
                connection.Send(new Envelope(MessageType.QueueRefused, requestId, ProtocolSerializer.Serialize(new QueueRefused(reason))));
            }
        }
        catch (Exception exception)
        {
            LogNoCheck(exception, player.Value, join.TableId);
            connection.Close(WebSocketCloseStatus.InternalServerError);
        }
    }

    [LoggerMessage(LogLevel.Error, "The join of player {PlayerId} at table {TableId} cannot be checked")]
    private partial void LogNoCheck(Exception exception, Guid playerId, int? tableId);

    [LoggerMessage(LogLevel.Error, "The profile or the match of player {PlayerId} is not available")]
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
