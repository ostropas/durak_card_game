using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Table;
using Durak.Contracts;
using NUnit.Framework;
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

        [SetUp]
        public void SetUp()
        {
            _match = new FakeMatch();
            _hand = new FakeHandView();
            _table = new FakeTableView();
            _lifetime = new ScopeLifetime();
            _play = new CardPlay(_match, _match, _lifetime);
            _play.Initialize();
            new HandPresenter(_hand, _match, _play, _lifetime).Initialize();
            new TablePresenter(_table, _match, _play, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _play.Dispose();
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
