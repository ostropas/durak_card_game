using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Network;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class RealtimeClientTests
    {
        private static readonly Guid Player = new("0a1b2c3d-0000-0000-0000-000000000001");

        private FakeTransport _transport;
        private FakeIdTokenSource _idTokens;
        private FakeAppLifecycle _lifecycle;
        private FakeTimeProvider _time;
        private ExtremeRandom _random;
        private RecordingLogHandler _log;
        private CancellationTokenSource _app;
        private RealtimeClient _client;

        [SetUp]
        public void SetUp()
        {
            _transport = new FakeTransport();
            _idTokens = new FakeIdTokenSource();
            _lifecycle = new FakeAppLifecycle();
            _time = new FakeTimeProvider();
            _random = new ExtremeRandom();
            _log = new RecordingLogHandler();
            _app = new CancellationTokenSource();
            _client = new RealtimeClient(_transport, _idTokens, _lifecycle, _time, new Retries(_time, _random), new Logger(_log));
        }

        [TearDown]
        public void TearDown()
        {
            _app.Cancel();
            _client.Dispose();
            _app.Dispose();
        }

        [Test]
        public void Start_SaysHelloWithTheTokenAndIsConnectedAfterWelcome()
        {
            Start();

            var hello = ProtocolSerializer.Deserialize<Hello>(_transport.Last.Sent[0].Payload);
            Assert.That(_transport.Last.Sent[0].Type, Is.EqualTo(MessageType.Hello));
            Assert.That(hello, Is.EqualTo(new Hello(ProtocolVersion.Current, "token 1")));
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connecting));

            Welcome();

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));
        }

        [Test]
        public void Token_IsNeverLogged()
        {
            Start();
            Welcome();
            _transport.Last.Close(WebSocketCloseStatus.PolicyViolation);

            Assert.That(_log.Messages, Is.Not.Empty);
            Assert.That(_log.Messages, Has.None.Contains("token 1"));
        }

        [Test]
        public void Connected_PingsEveryFiveSeconds()
        {
            Start();
            Seconds(5);
            Assert.That(_transport.Last.Pings, Is.Zero, "the server takes nothing but Hello before Welcome");

            Welcome();
            Seconds(4.9);
            Assert.That(_transport.Last.Pings, Is.Zero);
            Seconds(5.2);

            Assert.That(_transport.Last.Pings, Is.EqualTo(2));
        }

        [Test]
        public void Message_IsSentOnlyWhileConnected()
        {
            Start();
            _client.SendIfConnected(MessageType.Take, new Take(1));
            Welcome();
            _client.SendIfConnected(MessageType.Take, new Take(2), requestId: 5);
            var lost = _transport.Last;
            lost.Close(WebSocketCloseStatus.EndpointUnavailable);
            _client.SendIfConnected(MessageType.Take, new Take(3));
            Seconds(1);
            Welcome();

            Assert.That(_transport.Last, Is.Not.SameAs(lost));
            Assert.That(_transport.Last.Sent.Select(sent => sent.Type), Is.EqualTo(new[] { MessageType.Hello }));
            Assert.That(lost.Sent.Select(sent => sent.Type), Is.EqualTo(new[] { MessageType.Hello, MessageType.Take }));
            Assert.That(ProtocolSerializer.Deserialize<Take>(lost.Sent[1].Payload), Is.EqualTo(new Take(2)));
            Assert.That(lost.Sent[1].RequestId, Is.EqualTo(5));
        }

        [Test]
        public void RequestIds_AreNotRepeatedAfterAReconnect()
        {
            Start();
            Welcome();
            var before = _client.NextRequestId();
            _transport.Last.Close(WebSocketCloseStatus.EndpointUnavailable);
            Seconds(1);
            Welcome();

            Assert.That(new[] { 0u, before, _client.NextRequestId() }, Is.Unique);
        }

        [Test]
        public void SlowSend_HoldsBackTheNextMessage()
        {
            Start();
            Welcome();
            var slow = new UniTaskCompletionSource();
            _transport.Last.PendingSend = slow;

            _client.SendIfConnected(MessageType.Take, new Take(1));
            _client.SendIfConnected(MessageType.Done, new Done(2));
            Seconds(5);
            Assert.That(_transport.Last.Sent, Has.Count.EqualTo(2), "a WebSocket allows one send at a time");
            _transport.Last.PendingSend = null;
            slow.TrySetResult();

            Assert.That(
                _transport.Last.Sent.Select(sent => sent.Type),
                Is.EqualTo(new[] { MessageType.Hello, MessageType.Take, MessageType.Done, MessageType.Ping }));
        }

        [Test]
        public void ReceivedMessages_ArePublishedOnceTheClientCanAnswer()
        {
            var received = new List<MessageType>();
            using var subscription = _client.Received.Subscribe(envelope =>
            {
                received.Add(envelope.Type);
                _client.SendIfConnected(MessageType.QueueJoin, new QueueJoin());
            });
            Start();

            Welcome();
            _transport.Last.Receive(MessageType.MatchFound);

            Assert.That(received, Is.EqualTo(new[] { MessageType.Welcome, MessageType.MatchFound }));
            Assert.That(_transport.Last.Sent.Count(sent => sent.Type == MessageType.QueueJoin), Is.EqualTo(2));
        }

        [Test]
        public void Silence_EndsTheConnectionAfterFifteenSeconds()
        {
            Start();
            Welcome();
            Seconds(10);
            _transport.Last.Receive(MessageType.Pong);
            Seconds(14.9);
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));

            Seconds(0.1);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
            Assert.That(_transport.Last.Disposed, Is.True);
        }

        [Test]
        public void LostConnection_StopsItsPingsAndConnectsAgain()
        {
            Start();
            Welcome();
            var lost = _transport.Last;

            lost.Close(WebSocketCloseStatus.EndpointUnavailable);
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
            Seconds(1);
            Welcome();
            Seconds(5);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));
            Assert.That(lost.Pings, Is.Zero);
            Assert.That(_transport.Last, Is.Not.SameAs(lost));
            Assert.That(_idTokens.Refreshes, Is.EqualTo(new[] { false, false }));
        }

        [Test]
        public void UnreachableServer_IsTriedLessAndLessOften()
        {
            _transport.Unreachable = true;
            Start();

            foreach (var seconds in new[] { 1, 2, 4, 8, 16, 30, 30 })
            {
                var attempts = _transport.Attempts;
                Seconds(seconds - 0.1);
                Assert.That(_transport.Attempts, Is.EqualTo(attempts), $"before {seconds} s");
                Seconds(0.1);
                Assert.That(_transport.Attempts, Is.EqualTo(attempts + 1), $"after {seconds} s");
            }

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
        }

        [Test]
        public void Welcome_ResetsTheRetryDelay()
        {
            _transport.Unreachable = true;
            Start();
            Seconds(1);
            _transport.Unreachable = false;
            Seconds(2);
            Welcome();

            _transport.Last.Close(WebSocketCloseStatus.EndpointUnavailable);
            Seconds(1);

            Assert.That(_transport.Connections, Has.Count.EqualTo(2));
        }

        [Test]
        public void FailedSignIn_IsRetried()
        {
            _idTokens.Failure = new InvalidOperationException("no network");
            Start();
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));

            _idTokens.Failure = null;
            Seconds(1);
            Welcome();

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));
        }

        [Test]
        public void RefusedToken_IsRefreshedOnceThenTheClientStops()
        {
            Start();
            _transport.Last.Close(WebSocketCloseStatus.PolicyViolation);
            Seconds(1);
            Assert.That(_idTokens.Refreshes, Is.EqualTo(new[] { false, true }));

            _transport.Last.Close(WebSocketCloseStatus.PolicyViolation);
            Seconds(120);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.SignInFailed));
            Assert.That(_transport.Attempts, Is.EqualTo(2));
        }

        [Test]
        public void RefusalAfterAnAcceptedRefresh_IsRefreshedAgain()
        {
            Start();
            _transport.Last.Close(WebSocketCloseStatus.PolicyViolation);
            Seconds(1);
            Welcome();

            _transport.Last.Close(WebSocketCloseStatus.PolicyViolation);
            Seconds(1);
            Welcome();

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));
        }

        [Test]
        public void ReplacedSession_DoesNotConnectAgain()
        {
            Start();
            Welcome();

            _transport.Last.Receive(MessageType.SessionReplaced);
            Seconds(120);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.SignedInElsewhere));
            Assert.That(_transport.Attempts, Is.EqualTo(1));
        }

        [Test]
        public void OutdatedClient_DoesNotConnectAgain()
        {
            Start();

            _transport.Last.Receive(MessageType.UpdateRequired, new UpdateRequired(ProtocolVersion.Current + 1));
            Seconds(120);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.UpdateRequired));
            Assert.That(_transport.Attempts, Is.EqualTo(1));
        }

        [Test]
        public void ClosedApp_EndsTheConnectionQuietly()
        {
            Start();
            Welcome();
            var logged = _log.Messages.Count;

            _app.Cancel();
            Seconds(120);

            Assert.That(_transport.Last.Disposed, Is.True);
            Assert.That(_transport.Attempts, Is.EqualTo(1));
            Assert.That(_log.Messages, Has.Count.EqualTo(logged));
        }

        [Test]
        public void ClosedAppBetweenAttempts_StopsTrying()
        {
            _transport.Unreachable = true;
            Start();

            _app.Cancel();
            Seconds(120);

            Assert.That(_transport.Attempts, Is.EqualTo(1));
        }

        [Test]
        public void SignInWithoutAnAnswer_IsGivenUpAfterFifteenSeconds()
        {
            _idTokens.Pending = new UniTaskCompletionSource<string>();
            Start();
            Seconds(14.9);
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connecting));

            Seconds(0.1);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
            Seconds(1);
            Assert.That(_idTokens.Refreshes, Has.Count.EqualTo(2));
        }

        [Test]
        public void ServerWithoutAnAnswer_IsGivenUpAfterFifteenSeconds()
        {
            _transport.Pending = new UniTaskCompletionSource();
            Start();
            Seconds(14.9);
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connecting));

            Seconds(0.1);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
            Seconds(1);
            Assert.That(_transport.Attempts, Is.EqualTo(2));
        }

        [Test]
        public void SlowStart_HasTheWholeLimitForEveryStep()
        {
            _idTokens.Pending = new UniTaskCompletionSource<string>();
            _transport.Pending = new UniTaskCompletionSource();
            Start();

            Seconds(14);
            _idTokens.Pending.TrySetResult("slow token");
            Seconds(14);
            _transport.Pending.TrySetResult();
            Seconds(14);
            Welcome();

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));
            Assert.That(_transport.Attempts, Is.EqualTo(1));
        }

        [Test]
        public void RetryDelay_IsShortenedByUpToHalf()
        {
            _transport.Unreachable = true;
            _random.Lowest = true;
            Start();

            Seconds(0.4);
            Assert.That(_transport.Attempts, Is.EqualTo(1));
            Seconds(0.1);

            Assert.That(_transport.Attempts, Is.EqualTo(2));
        }

        [Test]
        public void UnreadableMessage_IsReportedAsAnExceptionAndRetried()
        {
            Start();

            _transport.Last.Receive(MessageType.Welcome, new byte[] { 0xC0 });

            Assert.That(_log.Messages, Has.Count.EqualTo(1));
            Assert.That(_log.Messages[0], Does.Not.StartWith("Realtime"), "a warning would not reach Crashlytics");
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
        }

        [Test]
        public void PausedApp_ClosesTheConnectionAndConnectsAtOnceWhenResumed()
        {
            Start();
            Welcome();
            var closed = _transport.Last;

            _lifecycle.Paused.Value = true;
            Assert.That(closed.Disposed, Is.True);
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
            Seconds(120);
            Assert.That(_transport.Attempts, Is.EqualTo(1));

            _lifecycle.Paused.Value = false;
            Welcome();

            Assert.That(_transport.Attempts, Is.EqualTo(2));
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connected));
        }

        [Test]
        public void AppPausedDuringTheFirstAttempt_IsStillConnectingWhenResumed()
        {
            Start();

            _lifecycle.Paused.Value = true;
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connecting), "nothing has failed yet");
            _lifecycle.Paused.Value = false;

            Assert.That(_transport.Attempts, Is.EqualTo(2));
            Assert.That(Status, Is.EqualTo(ConnectionStatus.Connecting));

            _transport.Last.Close(WebSocketCloseStatus.EndpointUnavailable);

            Assert.That(Status, Is.EqualTo(ConnectionStatus.Retrying));
        }

        [Test]
        public void ResumedApp_DoesNotWaitForTheRetryDelay()
        {
            _transport.Unreachable = true;
            Start();
            Seconds(1 + 2 + 4);
            var attempts = _transport.Attempts;

            _lifecycle.Paused.Value = true;
            _lifecycle.Paused.Value = false;

            Assert.That(_transport.Attempts, Is.EqualTo(attempts + 1));
        }

        [Test]
        public void ResumedApp_StaysOfflineAfterAFinalRefusal()
        {
            Start();
            Welcome();
            _transport.Last.Receive(MessageType.SessionReplaced);

            _lifecycle.Paused.Value = true;
            _lifecycle.Paused.Value = false;

            Assert.That(Status, Is.EqualTo(ConnectionStatus.SignedInElsewhere));
            Assert.That(_transport.Attempts, Is.EqualTo(1));
        }

        [Test]
        public void AppClosedWhilePaused_NeverConnectsAgain()
        {
            Start();
            _lifecycle.Paused.Value = true;

            _app.Cancel();
            _lifecycle.Paused.Value = false;

            Assert.That(_transport.Attempts, Is.EqualTo(1));
        }

        private ConnectionStatus Status => _client.Status.CurrentValue;

        private void Start() => _client.Run(_app.Token).GetAwaiter().GetResult();

        private void Welcome() => _transport.Last.Receive(MessageType.Welcome, new Welcome(Player));

        private void Seconds(double seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));
    }
}
