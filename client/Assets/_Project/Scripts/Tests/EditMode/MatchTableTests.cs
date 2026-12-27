using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Table;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchTableTests
    {
        private FakeMatch _match;
        private FakeHandView _hand;
        private FakeTableView _table;
        private ScopeLifetime _lifetime;
        private CardPlay _play;
        private FakeTimeProvider _time;
        private MatchPlayback _playback;

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _hand = new FakeHandView();
            _table = new FakeTableView();
            _lifetime = new ScopeLifetime();
            _time = new FakeTimeProvider();
            _playback = new MatchPlayback(_match, new FakeSettings(), _time, _lifetime);
            _playback.Initialize();
            _play = new CardPlay(_match, _playback, _match, _lifetime);
            _play.Initialize();
            new HandPresenter(_hand, _match, _playback, _play, _lifetime).Initialize();
            new TablePresenter(_table, _playback, _play, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _play.Dispose();
            _playback.Dispose();
        }

        [Test]
        public void Hand_IsSortedBySuitAndRankWithTrumpsLast()
        {
            _match.Value.Value = State(hand: new[] { NineOfSpades, EightOfHearts, TenOfClubs, SixOfDiamonds, SevenOfDiamonds, SixOfClubs });

            Assert.That(
                _hand.Shown.Select(card => card.Card),
                Is.EqualTo(new[] { SixOfClubs, TenOfClubs, EightOfHearts, NineOfSpades, SixOfDiamonds, SevenOfDiamonds }));
        }

        [Test]
        public void Hand_RaisesPlayableCardsAndDimsTheRest()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs }, actions: new[] { Attack(TenOfClubs), Done() });

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Dimmed, HandCardPose.Raised }));
        }

        [Test]
        public void Hand_WithEveryCardPlayable_StaysInLine()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs }, actions: new[] { Attack(SixOfClubs), Attack(TenOfClubs) });

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Resting }));
        }

        [Test]
        public void HandAndTable_AreEmptyBetweenMatches()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs }, table: Table(EightOfHearts));
            Assert.That(_table.Shown, Has.Length.EqualTo(1));

            _match.Value.Value = null;

            Assert.That(_hand.Shown, Is.Empty);
            Assert.That(_table.Shown, Is.Empty);
        }

        [Test]
        public void Table_ShowsEveryAttackWithItsDefense()
        {
            _match.Value.Value = State(table: new[] { new TableSlot(SixOfClubs, TenOfClubs), new TableSlot(EightOfHearts, null) });

            Assert.That(_table.Shown.Select(card => card.Attack), Is.EqualTo(new[] { SixOfClubs, EightOfHearts }));
            Assert.That(_table.Shown.Select(card => card.Defense), Is.EqualTo(new[] { TenOfClubs, null }));
        }

        [Test]
        public void TappedCard_WithOnePlay_IsPlayedAtOnce()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs }, actions: new[] { Attack(TenOfClubs) });

            _hand.Taps.OnNext(SixOfClubs);
            Assert.That(_match.Played, Is.Empty);
            _hand.Taps.OnNext(TenOfClubs);

            Assert.That(_match.Played, Is.EqualTo(new[] { Attack(TenOfClubs) }));
        }

        [Test]
        public void TappedCard_WithSeveralTargets_WaitsForATapOnTheTable()
        {
            ShowTwoTargets();

            _hand.Taps.OnNext(SixOfDiamonds);

            Assert.That(_match.Played, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Selected, HandCardPose.Resting }));
            Assert.That(_table.Shown.Select(card => card.IsTarget), Is.EqualTo(new[] { true, true, false }));

            _table.Taps.OnNext(SevenOfDiamonds);
            Assert.That(_match.Played, Is.Empty);
            _table.Taps.OnNext(EightOfHearts);

            Assert.That(_match.Played, Is.EqualTo(new[] { Defend(SixOfDiamonds, EightOfHearts) }));
        }

        [Test]
        public void SelectedCard_TappedAgain_IsPutBack()
        {
            ShowTwoTargets();
            _hand.Taps.OnNext(SixOfDiamonds);

            _hand.Taps.OnNext(SixOfDiamonds);

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Resting, HandCardPose.Resting }));
            Assert.That(_table.Shown.Any(card => card.IsTarget), Is.False);
        }

        [Test]
        public void TableTap_WithoutASelectedCard_PlaysNothing()
        {
            ShowTwoTargets();

            _table.Taps.OnNext(EightOfHearts);

            Assert.That(_match.Played, Is.Empty);
        }

        [Test]
        public void PlayedCard_StaysRaisedUntilItLandsOnTheTable()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, EightOfHearts }, actions: new[] { Attack(SixOfClubs), Attack(EightOfHearts) });
            _hand.Taps.OnNext(SixOfClubs);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Selected, HandCardPose.Resting }));

            _match.Value.Value = State(hand: new[] { EightOfHearts }, table: Table(SixOfClubs), events: Attacked(1, SixOfClubs));
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Selected, HandCardPose.Dimmed }));
            Assert.That(_table.Shown, Is.Empty);

            _time.Advance(MatchFrames.Flight);
            Assert.That(_hand.Shown.Select(card => card.Card), Is.EqualTo(new[] { EightOfHearts }));
            Assert.That(_table.Shown.Single().Attack, Is.EqualTo(SixOfClubs));
        }

        [Test]
        public void Hand_AnswersACardOnlyOnceItIsOnTheTable()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs }, defending: true);
            _match.Value.Value = State(
                hand: new[] { SixOfClubs, TenOfClubs },
                table: Table(SixOfDiamonds),
                actions: new[] { Defend(TenOfClubs, SixOfDiamonds) },
                defending: true,
                events: Attacked(0, SixOfDiamonds));
            Assert.That(_table.Shown, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Dimmed, HandCardPose.Dimmed }));
            _hand.Taps.OnNext(TenOfClubs);
            Assert.That(_match.Played, Is.Empty);

            _time.Advance(MatchFrames.Flight);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Dimmed, HandCardPose.Raised }));
            _hand.Taps.OnNext(TenOfClubs);

            Assert.That(_match.Played, Is.EqualTo(new[] { Defend(TenOfClubs, SixOfDiamonds) }));
        }

        [Test]
        public void RejectedCard_GoesBackToTheHand()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, EightOfHearts }, actions: new[] { Attack(SixOfClubs), Attack(EightOfHearts) });
            _hand.Taps.OnNext(SixOfClubs);

            _match.Rejections.OnNext(Unit.Default);

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Resting }));
        }

        [Test]
        public void HandAndTable_AreToldHowTheCardsMove()
        {
            _match.Value.Value = State(hand: new[] { TenOfClubs }, table: Table(SixOfClubs));
            _time.Advance(MatchFrames.LastLook);

            _match.Value.Value = State(hand: new[] { TenOfClubs, EightOfHearts }, events: Beaten(1));
            Assert.That(_table.Motion, Is.EqualTo(MatchMotion.Beaten));
            _time.Advance(MatchFrames.Flight);

            Assert.That(_hand.Motion, Is.EqualTo(MatchMotion.Move));
        }

        [Test]
        public void NewState_DropsTheSelection()
        {
            ShowTwoTargets();
            _hand.Taps.OnNext(SixOfDiamonds);

            ShowTwoTargets();

            Assert.That(Poses(), Has.None.EqualTo(HandCardPose.Selected));
        }

        private void ShowTwoTargets() =>
            _match.Value.Value = State(
                hand: new[] { TenOfClubs, SixOfDiamonds, TenOfDiamonds },
                table: Table(SixOfClubs, EightOfHearts, SevenOfDiamonds),
                actions: new[]
                {
                    Defend(TenOfClubs, SixOfClubs),
                    Defend(SixOfDiamonds, SixOfClubs),
                    Defend(SixOfDiamonds, EightOfHearts),
                    Defend(TenOfDiamonds, SixOfClubs),
                    Defend(TenOfDiamonds, EightOfHearts),
                    Defend(TenOfDiamonds, SevenOfDiamonds),
                    Take()
                },
                defending: true);

        private HandCardPose[] Poses() => _hand.Shown.Select(card => card.Pose).ToArray();
    }
}
