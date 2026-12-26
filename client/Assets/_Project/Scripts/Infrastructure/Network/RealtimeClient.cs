using System;
using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Randomness;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Lifecycle;
using Durak.Contracts;
using MessagePack;
using R3;
using UnityEngine;

namespace Durak.Client.Infrastructure.Network
{
    public sealed class RealtimeClient : IInitializationStep, IConnectionStatusModel, IRealtimeClient, IDisposable
    {
        private const string Tag = "Realtime";
        private const uint NoRequest = 0;
        private const int FirstRetryMilliseconds = 1_000;
        private const int LongestRetryMilliseconds = 30_000;

        private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(15);

        private readonly ReactiveProperty<ConnectionStatus> _status = new(ConnectionStatus.Connecting);
        private readonly Subject<Envelope> _received = new();
        private readonly IRealtimeTransport _transport;
        private readonly IIdTokenSource _idTokens;
        private readonly IAppLifecycle _lifecycle;
        private readonly TimeProvider _time;
        private readonly IRandom _random;
        private readonly ILogger _logger;
        private ChannelWriter<Envelope> _outgoing;

        public RealtimeClient(
            IRealtimeTransport transport,
            IIdTokenSource idTokens,
            IAppLifecycle lifecycle,
            TimeProvider time,
            IRandom random,
            ILogger logger)
        {
            _transport = transport;
            _idTokens = idTokens;
            _lifecycle = lifecycle;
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
        public Observable<Envelope> Received => _received;

        public UniTask Run(CancellationToken cancellation)
        {
            StayConnectedAsync(cancellation).Forget();
            return UniTask.CompletedTask;
        }

        public void SendIfConnected<T>(MessageType type, T message, uint requestId = NoRequest) =>
            _outgoing?.TryWrite(new Envelope(type, requestId, ProtocolSerializer.Serialize(message)));

        public void Dispose()
        {
            _status.Dispose();
            _received.Dispose();
        }

        private async UniTaskVoid StayConnectedAsync(CancellationToken cancellation)
        {
            try
            {
                _status.Value = await RunWhileResumedAsync(cancellation);
            }
            catch (Exception) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        // Android stops a paused app, so the connection would die unnoticed. It is closed on the pause and opened anew on the resume.
        private async UniTask<ConnectionStatus> RunWhileResumedAsync(CancellationToken cancellation)
        {
            while (true)
            {
                await WaitForResumeAsync(cancellation);
                using var untilPause = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                using var pausing = _lifecycle.IsPaused
                    .Where(static paused => paused)
                    .Subscribe(untilPause, static (_, source) => source.Cancel());
                try
                {
                    return await RunSessionsAsync(untilPause.Token);
                }
                catch (Exception) when (untilPause.IsCancellationRequested && !cancellation.IsCancellationRequested)
                {
                    _status.Value = ConnectionStatus.Retrying;
                }
            }
        }

        private async UniTask WaitForResumeAsync(CancellationToken cancellation)
        {
            var resumed = new UniTaskCompletionSource();
            using var waiting = _lifecycle.IsPaused
                .Where(static paused => !paused)
                .Subscribe(resumed, static (_, source) => source.TrySetResult());
            await resumed.Task.AttachExternalCancellation(cancellation);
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
                await connection.SendAsync(new Envelope(MessageType.Hello, NoRequest, hello), session.Token);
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
                _outgoing = null;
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
                        StartSending(connection, cancellation);
                        _status.Value = ConnectionStatus.Connected;
                        break;
                    case MessageType.UpdateRequired:
                        return SessionEnd.UpdateRequired;
                    case MessageType.SessionReplaced:
                        return SessionEnd.Replaced;
                }

                _received.OnNext(envelope);
            }

            _logger.LogWarning(Tag, $"The server closed the connection: {connection.CloseStatus}");
            return connection.CloseStatus == WebSocketCloseStatus.PolicyViolation ? SessionEnd.Refused : SessionEnd.Lost;
        }

        private void StartSending(IRealtimeConnection connection, CancellationToken cancellation)
        {
            var outgoing = Channel.CreateSingleConsumerUnbounded<Envelope>();
            _outgoing = outgoing.Writer;
            SendAsync(connection, outgoing.Reader, cancellation).Forget();
            PingAsync(outgoing.Writer, cancellation).Forget();
        }

        // One loop sends everything, because a WebSocket allows one send at a time.
        private static async UniTaskVoid SendAsync(IRealtimeConnection connection, ChannelReader<Envelope> outgoing, CancellationToken cancellation)
        {
            try
            {
                while (true)
                {
                    await connection.SendAsync(await outgoing.ReadAsync(cancellation), cancellation);
                }
            }
            catch (Exception)
            {
                // A failed send means a dead connection, and the receiving side ends the session and says why.
            }
        }

        private async UniTaskVoid PingAsync(ChannelWriter<Envelope> outgoing, CancellationToken cancellation)
        {
            var ping = new Envelope(MessageType.Ping, NoRequest, Array.Empty<byte>());
            while (true)
            {
                await DelayAsync(PingInterval, cancellation);
                outgoing.TryWrite(ping);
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
