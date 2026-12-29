using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    // The player sits at seat 1, the opponent holds 5 cards and 4 are discarded.
    public sealed class MatchPlaybackTests
    {
        private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);

        private FakeMatch _match;
        private FakeSettings _settings;
        private FakeTimeProvider _time;
        private ScopeLifetime _lifetime;
        private MatchPlayback _playback;
        private List<MatchFrame> _frames;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _settings = new FakeSettings();
            _time = new FakeTimeProvider();
            _lifetime = new ScopeLifetime();
            _playback = new MatchPlayback(_match, _settings, _time, _lifetime);
            _playback.Initialize();
            _frames = new List<MatchFrame>();
            _playback.Shown.Skip(1).Subscribe(_frames, static (frame, frames) => frames.Add(frame)).AddTo(_lifetime);
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _playback.Dispose();
        }

        [Test]
        public void MoveAfterAQuietMoment_IsShownAtOnce()
        {
            StartWith(State(hand: new[] { SixOfClubs, TenOfClubs }));

            var next = State(hand: new[] { TenOfClubs }, table: Table(SixOfClubs), events: Attacked(1, SixOfClubs));
            _match.Value.Value = next;

            Assert.That(_frames.Single().State, Is.SameAs(next));
            Assert.That(_frames.Single().Motion, Is.EqualTo(MatchMotion.Move));
        }

        [Test]
        public void MovesInARow_WaitForEachOther()
        {
            StartWith(State());

            _match.Value.Value = State(table: Table(SixOfClubs), events: Attacked(0, SixOfClubs));
            _match.Value.Value = State(table: Table(SixOfClubs, SixOfDiamonds), events: Attacked(0, SixOfDiamonds));

            Assert.That(ShownAttacks(), Is.EqualTo(new[] { SixOfClubs }));
            _time.Advance(MatchFrames.Flight - Moment);
            Assert.That(ShownAttacks(), Is.EqualTo(new[] { SixOfClubs }));
            _time.Advance(Moment);
            Assert.That(ShownAttacks(), Is.EqualTo(new[] { SixOfClubs, SixOfDiamonds }));
        }

        [Test]
        public void LastDefense_IsSeenBeforeTheTableClears()
        {
            StartWith(State(hand: new[] { TenOfClubs }, table: Table(SixOfClubs), defending: true));

            _match.Value.Value = State(hand: new[] { NineOfSpades }, events: new[] { Defended(1, TenOfClubs, SixOfClubs), Beaten(2) });

            var landed = _frames.Single().State.View;
            Assert.That(landed.Table, Is.EqualTo(new[] { new TableSlot(SixOfClubs, TenOfClubs) }));
            Assert.That(landed.Hand, Is.Empty);
            Assert.That(landed.CardCounts, Is.EqualTo(new[] { 5, 0 }));

            _time.Advance(MatchFrames.LastLook - Moment);
            Assert.That(_frames, Has.Count.EqualTo(1));
            _time.Advance(Moment);
            Assert.That(_frames[1].Motion, Is.EqualTo(MatchMotion.Beaten));
            Assert.That(_frames[1].State.View.Table, Is.Empty);
            Assert.That(_frames[1].State.View.DiscardCount, Is.EqualTo(6));
            Assert.That(_frames[1].State.View.Hand, Is.Empty);

            _time.Advance(MatchFrames.Flight);
            Assert.That(_frames[2].State, Is.SameAs(_match.Value.Value));
        }

        [Test]
        public void CardsThePlayerTakes_ComeToTheHand()
        {
            var table = new[] { new TableSlot(SixOfClubs, TenOfClubs), new TableSlot(SixOfDiamonds, null) };
            StartWith(State(hand: new[] { EightOfHearts }, table: table, defending: true, phase: MatchPhase.Taking));

            _match.Value.Value = State(events: Taken(1, 3));

            Assert.That(_frames[0].Motion, Is.EqualTo(MatchMotion.Taken));
            Assert.That(_frames[0].State.View.Hand, Is.EqualTo(new[] { EightOfHearts, SixOfClubs, TenOfClubs, SixOfDiamonds }));
            Assert.That(_frames[0].State.View.CardCounts, Is.EqualTo(new[] { 5, 4 }));
        }

        [Test]
        public void CardsTheOpponentTakes_AreOnlyCounted()
        {
            StartWith(State(hand: new[] { EightOfHearts }, table: Table(SixOfClubs, SixOfDiamonds), phase: MatchPhase.Taking));

            _match.Value.Value = State(events: Taken(0, 2));

            Assert.That(_frames[0].State.View.Hand, Is.EqualTo(new[] { EightOfHearts }));
            Assert.That(_frames[0].State.View.CardCounts, Is.EqualTo(new[] { 7, 1 }));
        }

        [Test]
        public void CardTakenBack_LeavesTheTableLikeTakenCards()
        {
            StartWith(State(table: Table(SixOfClubs, SixOfDiamonds), defending: true));

            var next = State(table: Table(SixOfClubs), actions: new[] { Take() }, defending: true, events: TakenBack(0, SixOfDiamonds));
            _match.Value.Value = next;

            Assert.That(_frames.Single().State, Is.SameAs(next));
            Assert.That(_frames.Single().Motion, Is.EqualTo(MatchMotion.Taken));
        }

        [Test]
        public void LastCardThrownIn_IsSeenBeforeItIsTaken()
        {
            StartWith(State(table: Table(SixOfClubs), defending: true, phase: MatchPhase.Taking));

            _match.Value.Value = State(events: new[] { Attacked(0, SixOfDiamonds), Taken(1, 2) });

            _time.Advance(MatchFrames.LastLook - Moment);
            Assert.That(ShownAttacks(), Is.EqualTo(new[] { SixOfClubs, SixOfDiamonds }));
            _time.Advance(Moment);
            Assert.That(ShownAttacks(), Is.Empty);
        }

        [Test]
        public void Actions_AreOfferedOnlyWithTheLatestState()
        {
            StartWith(State());
            _match.Value.Value = State(table: Table(SixOfClubs), actions: new[] { Take() }, defending: true, events: Attacked(0, SixOfClubs));
            Assert.That(_playback.ActionsOnceShown.CurrentValue, Is.EqualTo(new[] { Take() }));

            _match.Value.Value = State(table: Table(SixOfClubs, SixOfDiamonds), actions: new[] { Take() }, defending: true, events: Attacked(0, SixOfDiamonds));
            _match.Value.Value = State(table: Table(SixOfClubs, SixOfDiamonds, EightOfHearts), actions: new[] { Take() }, defending: true, events: Attacked(0, EightOfHearts));

            _time.Advance(MatchFrames.Flight);
            Assert.That(ShownAttacks(), Is.EqualTo(new[] { SixOfClubs, SixOfDiamonds }));
            Assert.That(_playback.ActionsOnceShown.CurrentValue, Is.Empty);
            _time.Advance(MatchFrames.Flight);
            Assert.That(_playback.ActionsOnceShown.CurrentValue, Is.EqualTo(new[] { Take() }));
        }

        [Test]
        public void EndOfTheMatch_IsShownAfterItsLastBout()
        {
            StartWith(State(hand: new[] { TenOfClubs }, table: Table(SixOfClubs), defending: true));

            _match.Value.Value = State(phase: MatchPhase.Finished, loser: 0, events: new[] { Defended(1, TenOfClubs, SixOfClubs), Beaten(2) });

            _time.Advance(MatchFrames.LastLook);
            Assert.That(_playback.Shown.CurrentValue.State.IsFinished, Is.False);
            _time.Advance(MatchFrames.Flight);
            Assert.That(_playback.Shown.CurrentValue.State.IsFinished, Is.True);
        }

        [Test]
        public void Snapshot_ReplacesWhatIsStillToBeShown()
        {
            StartWith(State());
            _match.Value.Value = State(table: Table(SixOfClubs), events: Attacked(0, SixOfClubs));
            _match.Value.Value = State(table: Table(SixOfClubs, SixOfDiamonds), events: Attacked(0, SixOfDiamonds));

            var snapshot = State(table: Table(EightOfHearts));
            _match.Value.Value = snapshot;
            _time.Advance(TimeSpan.FromMinutes(1));

            Assert.That(_frames.Last().State, Is.SameAs(snapshot));
            Assert.That(_frames.Last().Motion, Is.EqualTo(MatchMotion.Appear));
            Assert.That(_frames, Has.Count.EqualTo(2));

            var next = State(table: Table(EightOfHearts, NineOfSpades), events: Attacked(0, NineOfSpades));
            _match.Value.Value = next;
            Assert.That(_frames.Last().State, Is.SameAs(next));
            Assert.That(_frames, Has.Count.EqualTo(3));
        }

        [Test]
        public void NewMatch_IsDealtBeforeItCanBePlayed()
        {
            var dealt = State(hand: new[] { SixOfClubs }, actions: new[] { Attack(SixOfClubs) }, version: 0);

            _match.Value.Value = dealt;

            Assert.That(_frames.Single().Motion, Is.EqualTo(MatchMotion.Deal));
            Assert.That(_frames.Single().State.View, Is.SameAs(dealt.View));
            Assert.That(_playback.ActionsOnceShown.CurrentValue, Is.Empty);

            _time.Advance(MatchFrames.Deal(dealt.View) - Moment);
            Assert.That(_frames, Has.Count.EqualTo(1));
            _time.Advance(Moment);

            Assert.That(_frames.Last().State, Is.SameAs(dealt));
            Assert.That(_playback.ActionsOnceShown.CurrentValue, Is.EqualTo(new[] { Attack(SixOfClubs) }));
        }

        [Test]
        public void Deal_LastsUntilTheLastCardHasLanded()
        {
            var view = View(hand: new[] { SixOfClubs, TenOfClubs });

            var lastTurn = new[] { MatchFrames.DealTurnOfOpponentCard(view.CardCounts[0] - 1), MatchFrames.DealTurnOfOwnCard(view.Hand.Length - 1) }.Max();

            Assert.That(MatchFrames.Deal(view), Is.GreaterThanOrEqualTo(lastTurn + MatchFrames.Flight));
        }

        [Test]
        public void NewMatch_WithoutAnimations_CanBePlayedAtOnce()
        {
            _settings.Performance.Value = true;
            var dealt = State(hand: new[] { SixOfClubs }, actions: new[] { Attack(SixOfClubs) }, version: 0);

            _match.Value.Value = dealt;

            Assert.That(_frames.Last().State, Is.SameAs(dealt));
            Assert.That(_playback.ActionsOnceShown.CurrentValue, Is.EqualTo(new[] { Attack(SixOfClubs) }));
        }

        [Test]
        public void MoveMadeDuringTheDeal_IsShownAfterIt()
        {
            var dealt = State(version: 0);
            _match.Value.Value = dealt;

            _match.Value.Value = State(table: Table(SixOfClubs), events: Attacked(0, SixOfClubs));

            _time.Advance(MatchFrames.Deal(dealt.View));
            Assert.That(ShownAttacks(), Is.Empty);
            _time.Advance(MatchFrames.Flight);
            Assert.That(ShownAttacks(), Is.EqualTo(new[] { SixOfClubs }));
        }

        [Test]
        public void Playback_FarBehind_CatchesUpAtOnce()
        {
            StartWith(State());
            for (var i = 0; i < 20; i++)
            {
                _match.Value.Value = State(version: i + 8, events: new MatchEvent(MatchEventKind.PlayerDone, 0, null, null, 0));
            }

            _time.Advance(TimeSpan.FromSeconds(3));

            Assert.That(_playback.Shown.CurrentValue.State, Is.SameAs(_match.Value.Value));
        }

        [Test]
        public void LeavingTheMatch_ClearsTheTableAtOnce()
        {
            StartWith(State());
            _match.Value.Value = State(table: Table(SixOfClubs), events: Attacked(0, SixOfClubs));
            _match.Value.Value = State(table: Table(SixOfClubs, SixOfDiamonds), events: Attacked(0, SixOfDiamonds));

            _match.Value.Value = null;
            _time.Advance(TimeSpan.FromMinutes(1));

            Assert.That(_playback.Shown.CurrentValue, Is.Null);
        }

        private void StartWith(MatchState state)
        {
            _match.Value.Value = state;
            _time.Advance(TimeSpan.FromSeconds(10));
            _frames.Clear();
        }

        private Card[] ShownAttacks() => _playback.Shown.CurrentValue.State.View.Table.Select(slot => slot.Attack).ToArray();
    }
}
