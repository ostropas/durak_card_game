using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Infrastructure.Audio;
using Durak.Contracts;
using NUnit.Framework;
using UnityEngine;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchSoundsTests
    {
        private const int Opponent = 0;
        private const int Player = 1;

        private FakeMatch _match;
        private FakeTimeProvider _time;
        private FakeSoundBank _bank;
        private FakeAudio _audio;
        private RecordingLogHandler _log;
        private ScopeLifetime _lifetime;
        private CancellationTokenSource _scope;
        private MatchPlayback _playback;
        private MatchSounds _sounds;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _time = new FakeTimeProvider();
            _bank = new FakeSoundBank();
            _audio = new FakeAudio();
            _log = new RecordingLogHandler();
            _lifetime = new ScopeLifetime();
            _scope = new CancellationTokenSource();
            _playback = new MatchPlayback(_match, new FakeSettings(), _time, _lifetime);
            _sounds = new MatchSounds(_playback, _bank, _audio, new Logger(_log), _lifetime);
            _playback.Initialize();
            _sounds.StartAsync(_scope.Token).Forget();
        }

        [TearDown]
        public void TearDown()
        {
            _scope.Dispose();
            _lifetime.Dispose();
            _sounds.Dispose();
            _playback.Dispose();
        }

        [Test]
        public void NewMatch_SoundsLikeADeal()
        {
            _bank.Complete();

            Show(State(hand: new[] { SixOfClubs }, version: 0));

            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.CardsDealt }));
        }

        [Test]
        public void EveryCardPlayed_IsHeard()
        {
            StartWith(State());

            Show(State(table: Table(SixOfClubs), events: Attacked(0, SixOfClubs)));
            Show(State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, events: Defended(1, TenOfClubs, SixOfClubs)));

            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.CardPlayed, SoundId.CardPlayed }));
        }

        [Test]
        public void BeatenBout_IsHeardStepByStep()
        {
            StartWith(State(table: Table(SixOfClubs)));

            Show(State(deck: 10, events: new[] { Defended(1, TenOfClubs, SixOfClubs), Beaten(2) }));

            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.CardPlayed, SoundId.CardsBeaten, SoundId.CardsDrawn }));
        }

        [Test]
        public void TakenCards_AreHeard()
        {
            StartWith(State(table: Table(SixOfClubs), phase: MatchPhase.Taking));

            Show(State(events: Taken(0, 1)));

            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.CardsTaken }));
        }

        [Test]
        public void Snapshot_MovesCardsWithoutASound()
        {
            StartWith(State());

            Show(State(table: Table(SixOfClubs), deck: 10));

            Assert.That(Heard(), Is.Empty);
        }

        [Test]
        public void PlayersTurn_IsSignalledOnceUntilItPasses()
        {
            StartWith(State(clock: ClockOf(Opponent)));

            Show(State(clock: ClockOf(Player)));
            Show(State(clock: ClockOf(Player)));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn }));

            Show(State(clock: ClockOf(Opponent)));
            Show(State(clock: ClockOf(Player)));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn, SoundId.YourTurn }));
        }

        [Test]
        public void ThrowInDuringTheOpponentsTurn_IsNotSignalled()
        {
            StartWith(State(clock: ClockOf(Opponent)));

            Show(State(actions: new[] { Attack(SixOfDiamonds) }, clock: ClockOf(Opponent)));
            Assert.That(Heard(), Is.Empty);

            Show(State(actions: new[] { Attack(SixOfDiamonds), Done() }, clock: ClockOf(Player)));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn }));
        }

        [Test]
        public void TurnWithoutAClock_IsSignalledWhenTheMatchWaitsForThePlayer()
        {
            StartWith(State(table: Table(SixOfClubs), actions: new[] { Attack(SixOfDiamonds) }));

            Show(State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, actions: new[] { Done() }));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn }));

            Show(State(defending: true));
            Show(State(table: Table(EightOfHearts), actions: new[] { Take() }, defending: true));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn, SoundId.YourTurn }));

            Show(State(table: Table(EightOfHearts), defending: true, phase: MatchPhase.Taking));
            Show(State(table: Table(EightOfHearts), actions: new[] { Attack(EightOfClubs), Done() }, phase: MatchPhase.Taking));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn, SoundId.YourTurn, SoundId.YourTurn }));
        }

        [Test]
        public void TakeBackWhileTheBotThinks_IsNotThePlayersTurn()
        {
            StartWith(State(table: Table(SixOfClubs), actions: new[] { Take() }, defending: true, clock: ClockOf(Player)));

            Show(State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, actions: new[] { TakeBack(price: 50) }, defending: true));
            Assert.That(Heard(), Is.Empty);

            Show(State(table: Table(EightOfHearts), actions: new[] { Take() }, defending: true, clock: ClockOf(Player)));
            Assert.That(Heard(), Is.EqualTo(new[] { SoundId.YourTurn }));
        }

        [TestCase(0, new[] { SoundId.MatchWon })]
        [TestCase(1, new[] { SoundId.MatchLost })]
        [TestCase(null, new SoundId[0])]
        public void EndOfTheMatch_IsHeardOnce(int? loser, SoundId[] expected)
        {
            StartWith(State());

            Show(State(phase: MatchPhase.Finished, loser: loser));
            Show(State(phase: MatchPhase.Finished, loser: loser));

            Assert.That(Heard(), Is.EqualTo(expected));
        }

        [Test]
        public void MovesBeforeTheClipsLoad_AreSilent()
        {
            Show(State(version: 0));
            Show(State(table: Table(SixOfClubs), events: Attacked(0, SixOfClubs)));

            _bank.Complete();
            Assert.That(_audio.Played, Is.Empty);

            Show(State(table: Table(SixOfClubs, SixOfDiamonds), events: Attacked(0, SixOfDiamonds)));
            Assert.That(_audio.Played, Is.EqualTo(new[] { SoundId.CardPlayed }));
        }

        [Test]
        public void GameplayClips_AreKeptUntilTheTableCloses()
        {
            _bank.Complete();
            Assert.That(_bank.Loaded, Is.EqualTo(SoundGroup.Gameplay));

            _sounds.Dispose();

            Assert.That(_bank.Loaded, Is.Null);
        }

        [Test]
        public void FailedLoad_IsLoggedAndLeavesTheMatchSilent()
        {
            _bank.Fail("No clips.");

            Show(State(version: 0));

            Assert.That(_log.Messages, Is.EqualTo(new[] { "No clips." }));
            Assert.That(_audio.Played, Is.Empty);
        }

        [Test]
        public void TableClosedWhileLoading_LogsNothing()
        {
            _scope.Cancel();
            _bank.Complete();

            Assert.That(_log.Messages, Is.Empty);
            Assert.That(_bank.Loaded, Is.Null);
        }

        private void StartWith(MatchState state)
        {
            _bank.Complete();
            Show(state);
            _audio.Played.Clear();
        }

        private static SeatClock ClockOf(int seat) => new(seat, 30_000, 30_000);

        private void Show(MatchState state)
        {
            _match.Value.Value = state;
            _time.Advance(TimeSpan.FromSeconds(10));
        }

        private SoundId[] Heard() => _audio.Played.FindAll(static sound => sound != SoundId.None).ToArray();
    }
}
