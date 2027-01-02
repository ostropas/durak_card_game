using System;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Hand;
using Durak.Client.Gameplay.Match;
using Durak.Client.Gameplay.Table;
using Durak.Client.Gameplay.Tutorial;
using Durak.Client.Root.Tutorial;
using Durak.Contracts;
using NUnit.Framework;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MatchTableTests
    {
        private FakeMatch _match;
        private FakeRealtimeClient _client;
        private FakeHandView _hand;
        private FakeTableView _table;
        private ScopeLifetime _lifetime;
        private CardPlay _play;
        private FakeTimeProvider _time;
        private MatchPlayback _playback;
        private TutorialModel _tutorial;
        private TutorialGuide _guide;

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
            _client = new FakeRealtimeClient();
            _tutorial = new TutorialModel(_client, _lifetime);
            _tutorial.Initialize();
            _guide = new TutorialGuide(_tutorial, _playback, _match, _time, _lifetime);
            _guide.Initialize();
            new HandPresenter(_hand, _match, _playback, _play, _guide, _lifetime).Initialize();
            new TablePresenter(_table, _playback, _play, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _guide.Dispose();
            _tutorial.Dispose();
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
        public void DroppedCard_WithOnePlay_IsPlayedWhereverItLands([Values] bool ontoAnotherCard)
        {
            _match.Value.Value = State(
                hand: new[] { SixOfClubs, TenOfClubs },
                table: Table(SixOfDiamonds, SevenOfDiamonds),
                actions: new[] { Defend(TenOfClubs, SixOfDiamonds) },
                defending: true);

            _hand.Drop(SixOfClubs, SixOfDiamonds);
            Assert.That(_match.Played, Is.Empty);
            _hand.Drop(TenOfClubs, ontoAnotherCard ? SevenOfDiamonds : null);

            Assert.That(_match.Played, Is.EqualTo(new[] { Defend(TenOfClubs, SixOfDiamonds) }));
        }

        [Test]
        public void DroppedCard_WithSeveralTargets_BeatsTheOneItLandsOn()
        {
            ShowTwoTargets();

            _hand.Drop(SixOfDiamonds, EightOfHearts);

            Assert.That(_match.Played, Is.EqualTo(new[] { Defend(SixOfDiamonds, EightOfHearts) }));
        }

        [Test]
        public void DroppedCard_WithSeveralTargets_MissingThemAll_GoesBackAndShowsThem([Values] bool ontoAnotherCard)
        {
            ShowTwoTargets();

            _hand.Drop(SixOfDiamonds, ontoAnotherCard ? SevenOfDiamonds : null);

            Assert.That(_match.Played, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Selected, HandCardPose.Resting }));
            Assert.That(Targets(), Is.EqualTo(new[] { true, true, false }));
        }

        [Test]
        public void CardThatCanAlsoTransfer_DoesWhatItsPlaceSays([Values] bool beside)
        {
            _match.Value.Value = State(
                hand: new[] { EightOfDiamonds },
                table: Table(EightOfHearts, EightOfClubs),
                actions: new[] { Defend(EightOfDiamonds, EightOfHearts), Defend(EightOfDiamonds, EightOfClubs), Transfer(EightOfDiamonds), Take() },
                defending: true);

            _hand.Drop(EightOfDiamonds, beside ? null : EightOfClubs);

            Assert.That(_match.Played, Is.EqualTo(new[] { beside ? Transfer(EightOfDiamonds) : Defend(EightOfDiamonds, EightOfClubs) }));
        }

        [Test]
        public void CardThatCanAlsoTransfer_FlickedShortOfTheTable_GoesBackAndShowsItsTargets()
        {
            _match.Value.Value = State(
                hand: new[] { EightOfDiamonds, TenOfClubs },
                table: Table(EightOfHearts),
                actions: new[] { Defend(EightOfDiamonds, EightOfHearts), Transfer(EightOfDiamonds), Take() },
                defending: true);

            _hand.Flick(EightOfDiamonds);

            Assert.That(_match.Played, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Dimmed, HandCardPose.Selected }));
            Assert.That(Targets(), Is.EqualTo(new[] { true }));
        }

        [Test]
        public void CardThatCanOnlyTransfer_TransfersWhereverItLands([Values] bool ontoACard)
        {
            _match.Value.Value = State(
                hand: new[] { EightOfClubs, TenOfClubs },
                table: Table(EightOfHearts),
                actions: new[] { Transfer(EightOfClubs), Take() },
                defending: true);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Raised, HandCardPose.Dimmed }));

            _hand.Drop(EightOfClubs, ontoACard ? EightOfHearts : null);

            Assert.That(_match.Played, Is.EqualTo(new[] { Transfer(EightOfClubs) }));
        }

        [Test]
        public void Table_OffersThePlaceOfATransferOnlyWhileThereIsOne()
        {
            ShowBeatAndTransfer();
            Assert.That(_table.Transfer?.Rank, Is.EqualTo(Rank.Eight));
            Assert.That(_table.Transfer?.IsTarget, Is.False);

            _match.Value.Value = State(hand: new[] { EightOfClubs }, table: Table(EightOfHearts), actions: new[] { Take() }, defending: true);

            Assert.That(_table.Transfer, Is.Null);
        }

        [Test]
        public void CardInFingers_LightsThePlaceOfATransferOnlyIfItCanGoThere()
        {
            ShowBeatAndTransfer();

            _hand.PickUp(TenOfDiamonds);
            Assert.That(_table.Transfer?.IsTarget, Is.False);
            _hand.PutBack();
            _hand.PickUp(EightOfClubs);
            Assert.That(_table.Transfer?.IsTarget, Is.True);
            _hand.PutBack();

            Assert.That(_table.Transfer?.IsTarget, Is.False);
        }

        [Test]
        public void CardInFingers_GoesBackWhenTheTutorialStopsToExplain([Values] bool isTutorial)
        {
            Find(isTutorial);
            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs });
            _hand.PickUp(SixOfClubs);

            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs }, actions: new[] { Attack(SixOfClubs) }, discard: 0, version: 8);

            Assert.That(_play.Selected.CurrentValue, Is.EqualTo(isTutorial ? null : SixOfClubs));
        }

        [Test]
        public void CardInFingers_StaysThereWhileTheTutorialShowsAMove()
        {
            Find(isTutorial: true);
            _match.Value.Value = State(hand: new[] { SixOfDiamonds, TenOfClubs }, table: Table(SixOfClubs));
            _hand.PickUp(SixOfDiamonds);

            _match.Value.Value = State(
                hand: new[] { SixOfDiamonds, TenOfClubs },
                table: new[] { new TableSlot(SixOfClubs, EightOfClubs) },
                actions: new[] { Attack(SixOfDiamonds), Done() },
                version: 8);

            Assert.That(_guide.HintOrNull.CurrentValue?.Step, Is.EqualTo(TutorialStep.ThrowIn));
            Assert.That(_play.Selected.CurrentValue, Is.EqualTo(SixOfDiamonds));
        }

        [Test]
        public void TapWhileAnotherCardIsInFingers_LeavesTheSelectionToTheCarriedOne()
        {
            ShowBeatAndTransfer();
            _hand.PickUp(EightOfClubs);

            _hand.Taps.OnNext(TenOfDiamonds);
            Assert.That(_table.Transfer?.IsTarget, Is.True);
            _hand.PutBack();
            _hand.Taps.OnNext(TenOfDiamonds);

            Assert.That(Targets(), Is.EqualTo(new[] { true }));
        }

        [Test]
        public void FlickedCard_WithOnePlay_IsPlayed()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, TenOfClubs }, actions: new[] { Attack(SixOfClubs), Attack(TenOfClubs) });

            _hand.Flick(TenOfClubs);

            Assert.That(_match.Played, Is.EqualTo(new[] { Attack(TenOfClubs) }));
        }

        [Test]
        public void TappedCard_ShowsItsTargetsAndPlaysNothing()
        {
            ShowTwoTargets();

            _hand.Taps.OnNext(SixOfDiamonds);

            Assert.That(_match.Played, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Selected, HandCardPose.Resting }));
            Assert.That(Targets(), Is.EqualTo(new[] { true, true, false }));
        }

        [Test]
        public void SelectedCard_TappedAgain_IsPutBack()
        {
            ShowTwoTargets();
            _hand.Taps.OnNext(SixOfDiamonds);

            _hand.Taps.OnNext(SixOfDiamonds);

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Resting, HandCardPose.Resting }));
            Assert.That(Targets(), Has.None.True);
        }

        [Test]
        public void CardInFingers_ShowsItsTargetsUntilItIsPutBack()
        {
            ShowTwoTargets();

            _hand.PickUp(SixOfDiamonds);
            Assert.That(Targets(), Is.EqualTo(new[] { true, true, false }));
            _hand.PutBack();

            Assert.That(Targets(), Has.None.True);
            Assert.That(_match.Played, Is.Empty);
        }

        [Test]
        public void CardInFingers_FollowsWhatTheOpponentPlaysMeanwhile()
        {
            _match.Value.Value = State(
                hand: new[] { TenOfClubs, SixOfDiamonds },
                table: Table(SixOfClubs),
                actions: new[] { Defend(TenOfClubs, SixOfClubs), Defend(SixOfDiamonds, SixOfClubs) },
                defending: true);
            _hand.PickUp(SixOfDiamonds);

            ShowTwoTargets();
            Assert.That(Targets(), Is.EqualTo(new[] { true, true, false }));
            _hand.Drop(SixOfDiamonds, EightOfHearts);

            Assert.That(_match.Played, Is.EqualTo(new[] { Defend(SixOfDiamonds, EightOfHearts) }));
        }

        [Test]
        public void CardLiftedToThrowIn_DoesNotTransferWhatTheOpponentTransferredMeanwhile()
        {
            _match.Value.Value = State(
                hand: new[] { EightOfClubs, TenOfClubs },
                table: Table(EightOfHearts),
                actions: new[] { Attack(EightOfClubs) });
            _hand.PickUp(EightOfClubs);

            _match.Value.Value = State(
                hand: new[] { EightOfClubs, TenOfClubs },
                table: Table(EightOfHearts, EightOfDiamonds),
                actions: new[] { Transfer(EightOfClubs), Take() },
                defending: true,
                events: Transferred(0, EightOfDiamonds));
            _time.Advance(MatchFrames.Flight);
            _hand.Drop(EightOfClubs);
            Assert.That(_match.Played, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Selected, HandCardPose.Dimmed }));

            _hand.Drop(EightOfClubs);
            Assert.That(_match.Played, Is.EqualTo(new[] { Transfer(EightOfClubs) }));
        }

        [Test]
        public void CardLiftedToDefend_IsNotThrownInOnceTheOpponentTakesTheTransferBack()
        {
            _match.Value.Value = State(
                hand: new[] { EightOfClubs, TenOfClubs },
                table: Table(EightOfHearts, EightOfDiamonds),
                actions: new[] { Transfer(EightOfClubs), Take() },
                defending: true);
            _hand.PickUp(EightOfClubs);

            _match.Value.Value = State(
                hand: new[] { EightOfClubs, TenOfClubs },
                table: Table(EightOfHearts),
                actions: new[] { Attack(EightOfClubs) },
                events: TakenBack(0, EightOfDiamonds));
            _time.Advance(MatchFrames.Flight);
            _hand.Drop(EightOfClubs);
            Assert.That(_match.Played, Is.Empty);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Selected, HandCardPose.Dimmed }));

            _hand.Drop(EightOfClubs);
            Assert.That(_match.Played, Is.EqualTo(new[] { Attack(EightOfClubs) }));
        }

        [Test]
        public void CardLiftedRightAfterTheOwnTransfer_IsThrownIn()
        {
            _match.Value.Value = State(
                hand: new[] { EightOfClubs, EightOfDiamonds },
                table: Table(EightOfHearts),
                actions: new[] { Transfer(EightOfClubs), Transfer(EightOfDiamonds), Take() },
                defending: true);
            _hand.Drop(EightOfClubs);
            _hand.PickUp(EightOfDiamonds);

            _match.Value.Value = State(
                hand: new[] { EightOfDiamonds },
                table: Table(EightOfHearts, EightOfClubs),
                actions: new[] { Attack(EightOfDiamonds) },
                events: Transferred(1, EightOfClubs));
            _time.Advance(MatchFrames.Flight);
            _hand.Drop(EightOfDiamonds);

            Assert.That(_match.Played, Is.EqualTo(new[] { Transfer(EightOfClubs), Attack(EightOfDiamonds) }));
        }

        [Test]
        public void CardLiftedToBeatACard_DoesNothingElseOnceTheOpponentTakesThatCardBack([Values] bool canTransfer)
        {
            var beat = Defend(EightOfDiamonds, EightOfHearts);
            _match.Value.Value = State(
                hand: new[] { EightOfDiamonds, TenOfClubs },
                table: Table(EightOfHearts, EightOfClubs),
                actions: new[] { beat, Defend(EightOfDiamonds, EightOfClubs), Take() },
                defending: true);
            _hand.PickUp(EightOfDiamonds);

            _match.Value.Value = State(
                hand: new[] { EightOfDiamonds, TenOfClubs },
                table: Table(EightOfHearts),
                actions: canTransfer ? new[] { beat, Transfer(EightOfDiamonds), Take() } : new[] { beat, Take() },
                defending: true,
                events: TakenBack(0, EightOfClubs));
            _time.Advance(MatchFrames.Flight);
            _hand.Drop(EightOfDiamonds);
            Assert.That(_match.Played, Is.Empty);
            Assert.That(Targets(), Is.EqualTo(new[] { true }));

            _hand.Drop(EightOfDiamonds, EightOfHearts);
            Assert.That(_match.Played, Is.EqualTo(new[] { beat }));
        }

        [Test]
        public void CardLiftedWhileTheTableIsCleared_OpensTheNextBout()
        {
            _match.Value.Value = State(hand: new[] { EightOfClubs, NineOfSpades }, table: new[] { new TableSlot(SixOfClubs, TenOfClubs) }, defending: true);
            _time.Advance(TimeSpan.FromSeconds(1));
            _match.Value.Value = State(
                hand: new[] { EightOfClubs, NineOfSpades },
                actions: new[] { Attack(EightOfClubs), Attack(NineOfSpades) },
                events: Beaten(2));
            _hand.PickUp(EightOfClubs);

            _time.Advance(MatchFrames.LastLook + MatchFrames.Flight);
            _hand.Drop(EightOfClubs);

            Assert.That(_match.Played, Is.EqualTo(new[] { Attack(EightOfClubs) }));
        }

        [Test]
        public void CardInFingers_NoLongerInTheHand_IsForgotten()
        {
            ShowTwoTargets();
            _hand.PickUp(SixOfDiamonds);
            _match.Value.Value = State(hand: new[] { TenOfClubs });

            ShowTwoTargets();

            Assert.That(Targets(), Has.None.True);
        }

        [Test]
        public void PlayedCard_StaysWhereItWasDroppedUntilItLandsOnTheTable()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, EightOfHearts }, actions: new[] { Attack(SixOfClubs), Attack(EightOfHearts) });
            _match.BeingPlayed.Value = new[] { SixOfClubs };
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Played, HandCardPose.Resting }));

            _match.Value.Value = State(hand: new[] { EightOfHearts }, table: Table(SixOfClubs), events: Attacked(1, SixOfClubs));
            _match.BeingPlayed.Value = Array.Empty<Card>();
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Played, HandCardPose.Dimmed }));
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
            _hand.Drop(TenOfClubs);
            Assert.That(_match.Played, Is.Empty);

            _time.Advance(MatchFrames.Flight);
            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Dimmed, HandCardPose.Raised }));
            _hand.Drop(TenOfClubs);

            Assert.That(_match.Played, Is.EqualTo(new[] { Defend(TenOfClubs, SixOfDiamonds) }));
        }

        [Test]
        public void PlayedCard_StaysWhereItWasDropped_WhenTheOpponentMovesFirst()
        {
            ShowTwoTargets();
            _match.BeingPlayed.Value = new[] { SixOfDiamonds };

            ShowTwoTargets();

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Played, HandCardPose.Resting }));
        }

        [Test]
        public void PlayedCards_AreShownApartFromTheOneInFingers()
        {
            ShowTwoTargets();
            _match.BeingPlayed.Value = new[] { TenOfClubs, TenOfDiamonds };

            _hand.PickUp(SixOfDiamonds);

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Played, HandCardPose.Selected, HandCardPose.Played }));
        }

        [Test]
        public void RefusedCard_GoesBackToTheHand()
        {
            _match.Value.Value = State(hand: new[] { SixOfClubs, EightOfHearts }, actions: new[] { Attack(SixOfClubs), Attack(EightOfHearts) });
            _match.BeingPlayed.Value = new[] { SixOfClubs, EightOfHearts };

            _match.BeingPlayed.Value = new[] { EightOfHearts };

            Assert.That(Poses(), Is.EqualTo(new[] { HandCardPose.Resting, HandCardPose.Played }));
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

        private void Find(bool isTutorial) =>
            _client.Receive(MessageType.MatchFound, new MatchFound(Guid.NewGuid(), Seats(againstBot: true), IsTutorial: isTutorial));

        private void ShowBeatAndTransfer() =>
            _match.Value.Value = State(
                hand: new[] { EightOfClubs, TenOfDiamonds },
                table: Table(EightOfHearts),
                actions: new[] { Defend(TenOfDiamonds, EightOfHearts), Transfer(EightOfClubs), Take() },
                defending: true);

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

        private bool[] Targets() => _table.Shown.Select(card => card.IsTarget).ToArray();
    }
}
