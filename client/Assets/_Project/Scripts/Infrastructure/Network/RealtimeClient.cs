using System;
using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Initialization;
using Durak.Contracts;
using MessagePack;
using R3;
using UnityEngine;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class RealtimeClient : IInitializationStep, IConnectionStatusModel, IDisposable
    {
        private const string Tag = "Realtime";
        private const uint NoReply = 0;
        private const int FirstRetryMilliseconds = 1_000;
        private const int LongestRetryMilliseconds = 30_000;

        private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(15);

        private readonly ReactiveProperty<ConnectionStatus> _status = new(ConnectionStatus.Connecting);
        private readonly IRealtimeTransport _transport;
        private readonly IIdTokenSource _idTokens;
        private readonly TimeProvider _time;
        private readonly IRandom _random;
        private readonly ILogger _logger;

        public RealtimeClient(IRealtimeTransport transport, IIdTokenSource idTokens, TimeProvider time, IRandom random, ILogger logger)
        {
            _transport = transport;
            _idTokens = idTokens;
            _time = time;
            _random = random;
            _logger = logger;
        }

        private enum SessionEnd
        {
            Lost,
            Refused,
            UpdateRequired,
            Replaced
        }

        public ReadOnlyReactiveProperty<ConnectionStatus> Status => _status;

        public UniTask Run(CancellationToken cancellation)
        {
            StayConnectedAsync(cancellation).Forget();
            return UniTask.CompletedTask;
        }

        public void Dispose() => _status.Dispose();

        private async UniTaskVoid StayConnectedAsync(CancellationToken cancellation)
        {
            try
            {
                _status.Value = await RunSessionsAsync(cancellation);
            }
            catch (Exception) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTask<ConnectionStatus> RunSessionsAsync(CancellationToken cancellation)
        {
            var failures = 0;
            var refused = false;
            while (true)
            {
                var end = await RunSessionAsync(refused, cancellation);
                if (_status.Value == ConnectionStatus.Connected)
                {
                    failures = 0;
                    refused = false;
                }

                switch (end)
                {
                    case SessionEnd.Replaced:
                        return ConnectionStatus.SignedInElsewhere;
                    case SessionEnd.UpdateRequired:
                        return ConnectionStatus.UpdateRequired;
                    case SessionEnd.Refused when refused:
                        return ConnectionStatus.SignInFailed;
                    case SessionEnd.Refused:
                        refused = true;
                        break;
                }

                _status.Value = ConnectionStatus.Retrying;
                await DelayAsync(NextRetry(failures++), cancellation);
            }
        }

        private async UniTask<SessionEnd> RunSessionAsync(bool forceTokenRefresh, CancellationToken cancellation)
        {
            using var session = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            using var silence = _time.CreateTimer(
                static state => ((CancellationTokenSource)state).Cancel(), session, SilenceLimit, Timeout.InfiniteTimeSpan);
            try
            {
                var idToken = await _idTokens.GetAsync(forceTokenRefresh, session.Token);
                silence.Change(SilenceLimit, Timeout.InfiniteTimeSpan);
                using var connection = await _transport.ConnectAsync(session.Token);
                silence.Change(SilenceLimit, Timeout.InfiniteTimeSpan);
                var hello = ProtocolSerializer.Serialize(new Hello(ProtocolVersion.Current, idToken));
                await connection.SendAsync(new Envelope(MessageType.Hello, NoReply, hello), session.Token);
                return await ReceiveUntilTheEndAsync(connection, silence, session.Token);
            }
            catch (MessagePackSerializationException exception)
            {
                _logger.LogException(exception);
                return SessionEnd.Lost;
            }
            catch (Exception exception) when (!cancellation.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"No connection: {exception.Message}");
                return SessionEnd.Lost;
            }
            finally
            {
                session.Cancel();
            }
        }

        private async UniTask<SessionEnd> ReceiveUntilTheEndAsync(IRealtimeConnection connection, ITimer silence, CancellationToken cancellation)
        {
            while (await connection.ReceiveOrNullWhenClosedAsync(cancellation) is { } envelope)
            {
                silence.Change(SilenceLimit, Timeout.InfiniteTimeSpan);
                switch (envelope.Type)
                {
                    case MessageType.Welcome:
                        var welcome = ProtocolSerializer.Deserialize<Welcome>(envelope.Payload);
                        _logger.Log(Tag, $"Connected as player {welcome.PlayerId}");
                        _status.Value = ConnectionStatus.Connected;
                        PingAsync(connection, cancellation).Forget();
                        break;
                    case MessageType.UpdateRequired:
                        return SessionEnd.UpdateRequired;
                    case MessageType.SessionReplaced:
                        return SessionEnd.Replaced;
                }
            }

            _logger.LogWarning(Tag, $"The server closed the connection: {connection.CloseStatus}");
            return connection.CloseStatus == WebSocketCloseStatus.PolicyViolation ? SessionEnd.Refused : SessionEnd.Lost;
        }

        private async UniTaskVoid PingAsync(IRealtimeConnection connection, CancellationToken cancellation)
        {
            try
            {
                var ping = new Envelope(MessageType.Ping, NoReply, Array.Empty<byte>());
                while (true)
                {
                    await DelayAsync(PingInterval, cancellation);
                    await connection.SendAsync(ping, cancellation);
                }
            }
            catch (Exception)
            {
                // A failed ping means a dead connection, and the receiving side ends the session and says why.
            }
        }

        private TimeSpan NextRetry(int failures)
        {
            var limit = LongestRetryMilliseconds;
            if (failures < 5)
            {
                limit = FirstRetryMilliseconds << failures;
            }

            var half = limit / 2;
            return TimeSpan.FromMilliseconds(half + _random.Next(half + 1));
        }

        private async UniTask DelayAsync(TimeSpan delay, CancellationToken cancellation)
        {
            var elapsed = new UniTaskCompletionSource();
            using var timer = _time.CreateTimer(
                static state => ((UniTaskCompletionSource)state).TrySetResult(), elapsed, delay, Timeout.InfiniteTimeSpan);
            await elapsed.Task.AttachExternalCancellation(cancellation);
        }
    }
}
