using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Network.Recording;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchRecordingTests
    {
        private static readonly Guid Match = new("11111111-0000-0000-0000-000000000001");
        private static readonly Guid OtherMatch = new("22222222-0000-0000-0000-000000000002");

        private string _directory;
        private FakeTimeProvider _time;
        private FakeRealtimeClient _live;
        private ScopeLifetime _lifetime;
        private MatchRecorder _recorder;
        private RecordedMatchClient _played;
        private List<Envelope> _received;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            _time = new FakeTimeProvider();
            _live = new FakeRealtimeClient();
            _lifetime = new ScopeLifetime();
            _recorder = new MatchRecorder(_live, _time, _lifetime, _directory);
            _recorder.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _recorder.Dispose();
            _played?.Dispose();
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void RecordedMatch_ReadsBackWithItsMessagesAndThePausesBetweenThem()
        {
            _time.Advance(TimeSpan.FromSeconds(7));
            _live.Receive(MessageType.MatchFound, Found(Match));
            _time.Advance(TimeSpan.FromSeconds(2));
            _live.Receive(MessageType.MatchSnapshot, Snapshot(3));
            _time.Advance(TimeSpan.FromSeconds(5));
            _live.Receive(MessageType.MatchUpdate, Update(4));

            var recording = Recorded().Single();

            Assert.That(recording.Select(message => message.Envelope.Type), Is.EqualTo(new[] { MessageType.MatchFound, MessageType.MatchSnapshot, MessageType.MatchUpdate }));
            Assert.That(recording.Select(message => message.SincePrevious), Is.EqualTo(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5) }));
            Assert.That(ProtocolSerializer.Deserialize<MatchFound>(recording[0].Envelope.Payload).MatchId, Is.EqualTo(Match));
            Assert.That(ProtocolSerializer.Deserialize<MatchSnapshot>(recording[1].Envelope.Payload).StateVersion, Is.EqualTo(3));
            Assert.That(ProtocolSerializer.Deserialize<MatchUpdate>(recording[2].Envelope.Payload).StateVersion, Is.EqualTo(4));
        }

        [Test]
        public void MessagesThatTheTableDoesNotShow_AreLeftOut()
        {
            _live.Receive(MessageType.Welcome, new Welcome(Guid.NewGuid()));
            _live.Receive(MessageType.MatchFound, Found(Match));
            _live.Receive(MessageType.CommandReply, new CommandReply(CommandOutcome.Rejected, RejectionReason.NotYourTurn), requestId: 1);
            _live.Receive(MessageType.SeatStatusChanged, new SeatStatusChanged(0, SeatStatus.Disconnected));
            _live.Receive(MessageType.MatchEnded, new MatchEnded(Match, 16, 50));
            _live.Receive(MessageType.ProfileChanged, new ProfileChanged("Guest", 1050, 1016, 1));

            Assert.That(
                Recorded().Single().Select(message => message.Envelope.Type),
                Is.EqualTo(new[] { MessageType.MatchFound, MessageType.SeatStatusChanged, MessageType.MatchEnded }));
        }

        [Test]
        public void MessagesBeforeAnyMatch_AreNotRecorded()
        {
            _live.Receive(MessageType.SeatStatusChanged, new SeatStatusChanged(0, SeatStatus.Disconnected));

            Assert.That(Recorded(), Is.Empty);
        }

        [Test]
        public void ReturnToTheSameMatch_GoesOnInItsFile()
        {
            _live.Receive(MessageType.MatchFound, Found(Match));
            _live.Receive(MessageType.MatchSnapshot, Snapshot(3));
            _live.Receive(MessageType.MatchFound, Found(Match));
            _live.Receive(MessageType.MatchSnapshot, Snapshot(5));

            Assert.That(Recorded().Single(), Has.Count.EqualTo(4));
        }

        [Test]
        public void AnotherMatch_StartsAFileOfItsOwn()
        {
            _live.Receive(MessageType.MatchFound, Found(Match));
            _live.Receive(MessageType.MatchSnapshot, Snapshot(3));
            _live.Receive(MessageType.MatchFound, Found(OtherMatch));

            var matches = Recorded().Select(recording => ProtocolSerializer.Deserialize<MatchFound>(recording[0].Envelope.Payload).MatchId);

            Assert.That(matches, Is.EquivalentTo(new[] { Match, OtherMatch }));
        }

        [Test]
        public void Launch_WelcomesThePlayerBackToTheRecordedMatch_OnlyAfterTheLaunchHasGoneOn()
        {
            Play(Message(TimeSpan.Zero, MessageType.MatchFound, Found(Match)));

            _played.Run(default);

            Assert.That(_received, Is.Empty);

            _time.Advance(TimeSpan.Zero);

            Assert.That(_received.Select(envelope => envelope.Type), Is.EqualTo(new[] { MessageType.Welcome }));
            Assert.That(ProtocolSerializer.Deserialize<Welcome>(_received[0].Payload).ActiveMatchId, Is.EqualTo(Match));
        }

        [Test]
        public void QueueJoin_PlaysTheMatchWithItsPauses()
        {
            Play(
                Message(TimeSpan.Zero, MessageType.MatchFound, Found(Match)),
                Message(TimeSpan.FromSeconds(2), MessageType.MatchSnapshot, Snapshot(3)),
                Message(TimeSpan.FromSeconds(5), MessageType.MatchUpdate, Update(4)));

            Assert.That(_received, Is.Empty);

            _played.SendIfConnected(MessageType.QueueJoin, new QueueJoin());
            _time.Advance(TimeSpan.FromSeconds(2) - TimeSpan.FromTicks(1));

            Assert.That(_received.Select(envelope => envelope.Type), Is.EqualTo(new[] { MessageType.MatchFound }));

            _time.Advance(TimeSpan.FromTicks(1));

            Assert.That(_received.Select(envelope => envelope.Type), Is.EqualTo(new[] { MessageType.MatchFound, MessageType.MatchSnapshot }));

            _time.Advance(TimeSpan.FromSeconds(5));

            Assert.That(ProtocolSerializer.Deserialize<MatchUpdate>(_received[2].Payload).StateVersion, Is.EqualTo(4));
        }

        [Test]
        public void Concede_StopsTheMatch()
        {
            Play(
                Message(TimeSpan.Zero, MessageType.MatchFound, Found(Match)),
                Message(TimeSpan.FromSeconds(2), MessageType.MatchSnapshot, Snapshot(3)));
            _played.SendIfConnected(MessageType.QueueJoin, new QueueJoin());
            _time.Advance(TimeSpan.FromSeconds(1));

            _played.SendIfConnected(MessageType.Concede, new Concede(Match));
            _time.Advance(TimeSpan.FromSeconds(10));

            Assert.That(_received.Select(envelope => envelope.Type), Is.EqualTo(new[] { MessageType.MatchFound }));
        }

        [Test]
        public void QueueLeave_StopsTheMatch()
        {
            Play(
                Message(TimeSpan.Zero, MessageType.MatchFound, Found(Match)),
                Message(TimeSpan.FromSeconds(2), MessageType.MatchSnapshot, Snapshot(3)));
            _played.SendIfConnected(MessageType.QueueJoin, new QueueJoin());
            _time.Advance(TimeSpan.FromSeconds(1));

            _played.SendIfConnected(MessageType.QueueLeave, new QueueLeave());
            _time.Advance(TimeSpan.FromSeconds(10));

            Assert.That(_received.Select(envelope => envelope.Type), Is.EqualTo(new[] { MessageType.MatchFound }));
        }

        [Test]
        public void SecondQueueJoin_PlaysTheMatchFromItsStart()
        {
            Play(
                Message(TimeSpan.Zero, MessageType.MatchFound, Found(Match)),
                Message(TimeSpan.FromSeconds(2), MessageType.MatchSnapshot, Snapshot(3)),
                Message(TimeSpan.FromSeconds(5), MessageType.MatchUpdate, Update(4)));
            _played.SendIfConnected(MessageType.QueueJoin, new QueueJoin());
            _time.Advance(TimeSpan.FromSeconds(3));
            _received.Clear();

            _played.SendIfConnected(MessageType.QueueJoin, new QueueJoin());
            _time.Advance(TimeSpan.FromSeconds(4));

            Assert.That(_received.Select(envelope => envelope.Type), Is.EqualTo(new[] { MessageType.MatchFound, MessageType.MatchSnapshot }));
        }

        [Test]
        public void MatchService_ShowsThePlayedMatchAsItShowsALiveOne()
        {
            Play(
                Message(TimeSpan.Zero, MessageType.MatchFound, Found(Match)),
                Message(TimeSpan.FromSeconds(2), MessageType.MatchSnapshot, Snapshot(3)),
                Message(TimeSpan.FromSeconds(5), MessageType.MatchUpdate, Update(4)));
            using var service = new MatchService(_played, _played, new FakeSceneNavigation(), new Logger(new RecordingLogHandler()), new FakeTimeProvider(), _lifetime);

            service.Initialize();
            _time.Advance(TimeSpan.FromSeconds(2));

            Assert.That(service.State.CurrentValue.Version, Is.EqualTo(3));

            _time.Advance(TimeSpan.FromSeconds(5));

            Assert.That(service.State.CurrentValue.Version, Is.EqualTo(4));
            Assert.That(service.State.CurrentValue.View.Hand, Is.EqualTo(new[] { TenOfClubs }));
        }

        private static MatchFound Found(Guid match) => new(match, new[] { new MatchSeat(true), new MatchSeat(false) });

        private static MatchSnapshot Snapshot(int version) => new(version, View(new[] { SixOfClubs }), new[] { Attack(SixOfClubs) });

        private static MatchUpdate Update(int version) => new(version, Array.Empty<MatchEvent>(), View(new[] { TenOfClubs }), new[] { Attack(TenOfClubs) });

        private static RecordedMessage Message<T>(TimeSpan sincePrevious, MessageType type, T message) =>
            new(sincePrevious, new Envelope(type, 0, ProtocolSerializer.Serialize(message)));

        private IReadOnlyList<RecordedMessage>[] Recorded()
        {
            _recorder.Dispose();
            return Directory.Exists(_directory)
                ? Directory.GetFiles(_directory, $"*.{MatchRecordingFile.Extension}").Select(MatchRecordingFile.Read).ToArray()
                : Array.Empty<IReadOnlyList<RecordedMessage>>();
        }

        private void Play(params RecordedMessage[] recording)
        {
            _received = new List<Envelope>();
            _played = new RecordedMatchClient(recording, _time, _lifetime);
            _played.Received.Subscribe(_received.Add).AddTo(_lifetime);
        }
    }
}
