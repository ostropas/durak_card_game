using System.Collections.Generic;
using Durak.Client.Gameplay.Cards;
using Durak.Contracts;
using LitMotion;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;
using static Durak.Client.Tests.EditMode.Matches;

namespace Durak.Client.Tests.EditMode
{
    public sealed class CardFingersTests
    {
        private const string CardPrefab = "Assets/_Project/Prefabs/UI/Gameplay/MatchCard.prefab";
        private const int Finger = 1;
        private const int OtherFinger = 2;
        private const float CardWidth = 300f;

        private static readonly Vector2 OnTheTable = new(0f, 500f);

        private readonly List<CardView> _spawned = new();
        private readonly List<(string What, Card Card)> _done = new();
        private CardFingers _fingers;
        private CardView _six;
        private CardView _ten;

        [SetUp]
        public void SetUp()
        {
            _done.Clear();
            _fingers = new CardFingers();
            _fingers.Tapped.Subscribe(card => _done.Add(("tapped", card)));
            _fingers.PickedUp.Subscribe(card => _done.Add(("picked up", card)));
            _fingers.PutBack.Subscribe(card => _done.Add(("put back", card)));
            _fingers.Dropped.Subscribe(drop => _done.Add((drop.Reach == SwipeReach.Table ? "dropped" : "flicked", drop.View.Card)));
            _six = Spawn(SixOfClubs, Vector2.zero);
            _ten = Spawn(TenOfClubs, Vector2.zero);
        }

        [TearDown]
        public void TearDown()
        {
            _fingers.Dispose();
            foreach (var view in _spawned)
            {
                Object.DestroyImmediate(view.gameObject);
            }

            _spawned.Clear();
        }

        [Test]
        public void SlipOfTheFinger_IsATap()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, new Vector2(0f, 15f), 0f);
            _fingers.Release(Finger, new Vector2(0f, 15f), 0.1f);

            Assert.That(_done, Is.EqualTo(new[] { ("tapped", SixOfClubs) }));
        }

        [Test]
        public void CardLetGoOverTheTable_IsDropped_AndNotTapped()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, OnTheTable, 1f);
            Assert.That(_fingers.Carried, Is.SameAs(_six));
            _fingers.Release(Finger, OnTheTable, 2f);

            Assert.That(_done, Is.EqualTo(new[] { ("picked up", SixOfClubs), ("dropped", SixOfClubs) }));
            Assert.That(_fingers.Carried, Is.Null);
        }

        [Test]
        public void CardFlickedShortOfTheTable_IsNotTakenForOneDroppedOnIt()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, new Vector2(0f, 60f), 1f);
            _fingers.Release(Finger, new Vector2(0f, 120f), 1.1f);

            Assert.That(_done, Is.EqualTo(new[] { ("picked up", SixOfClubs), ("flicked", SixOfClubs) }));
        }

        [Test]
        public void TouchTakenAway_PutsTheCardBack([Values] bool everyTouch)
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, OnTheTable, 1f);

            if (everyTouch)
            {
                _fingers.TakeAllAway();
            }
            else
            {
                _fingers.TakeAway(Finger);
            }

            _fingers.Release(Finger, OnTheTable, 2f);

            Assert.That(_done, Is.EqualTo(new[] { ("picked up", SixOfClubs), ("put back", SixOfClubs) }));
        }

        [Test]
        public void NextFinger_TakesOverFromOneThatWasLost()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, OnTheTable, 1f);

            _fingers.Press(OtherFinger, _ten, Vector2.zero);
            _fingers.Move(OtherFinger, OnTheTable, 2f);
            _fingers.Release(OtherFinger, OnTheTable, 3f);

            Assert.That(_done, Is.EqualTo(new[]
            {
                ("picked up", SixOfClubs), ("put back", SixOfClubs), ("picked up", TenOfClubs), ("dropped", TenOfClubs)
            }));
        }

        [Test]
        public void CardLeftByALostFinger_IsTakenByTheNextOneAsItIs()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, OnTheTable, 1f);
            var carriedWidth = _six.Width;

            _fingers.Press(OtherFinger, _six, OnTheTable);
            _fingers.Move(OtherFinger, OnTheTable + Vector2.right * 100f, 2f);

            Assert.That(_fingers.Carried, Is.SameAs(_six));
            Assert.That(_six.Width, Is.EqualTo(carriedWidth));
            Assert.That((Vector2)_six.transform.localPosition, Is.EqualTo(OnTheTable + Vector2.right * 100f));
        }

        [Test]
        public void SameFinger_PressingTheCardItLost_TapsItAndPlaysNothing()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, OnTheTable, 1f);

            _fingers.Press(Finger, _six, OnTheTable);
            _fingers.Release(Finger, OnTheTable, 2f);

            Assert.That(_done, Is.EqualTo(new[] { ("picked up", SixOfClubs), ("put back", SixOfClubs), ("tapped", SixOfClubs) }));
        }

        [Test]
        public void FingerWhoseCardWasPutBackForAnother_CarriesNothingMore()
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Move(Finger, OnTheTable, 1f);
            _fingers.Press(OtherFinger, _ten, Vector2.zero);
            _fingers.Move(OtherFinger, OnTheTable, 2f);
            _done.Clear();

            _fingers.Move(Finger, Vector2.zero, 3f);
            Assert.That(_fingers.Carried, Is.SameAs(_ten));
            _fingers.Release(Finger, OnTheTable, 4f);

            Assert.That(_done, Is.Empty);
        }

        [Test]
        public void FingerWhoseCardWasPlayedWithoutIt_DoesNotCarryTheNextCardOfTheView([Values] bool carried)
        {
            _fingers.Press(Finger, _six, Vector2.zero);
            if (carried)
            {
                _fingers.Move(Finger, OnTheTable, 1f);
            }

            _fingers.Forget(_six);
            Show(_six, EightOfHearts, Vector2.zero);
            _done.Clear();
            _fingers.Move(Finger, OnTheTable, 2f);
            _fingers.Release(Finger, OnTheTable, 3f);

            Assert.That(_done, Is.Empty);
        }

        [Test]
        public void CardBeingPlayed_IsNeitherPickedUpNorTapped()
        {
            _six.Show(new CardPlace(SixOfClubs, Vector2.zero, CardWidth, isPlayed: true), CardArea.Hand);

            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Release(Finger, Vector2.zero, 1f);
            _fingers.Press(OtherFinger, _six, Vector2.zero);
            _fingers.Release(OtherFinger, OnTheTable, 2f);

            Assert.That(_done, Is.Empty);
        }

        [Test]
        public void CardOnTheTable_IsNotPickedUp()
        {
            _six.Show(new CardPlace(SixOfClubs, Vector2.zero, CardWidth), CardArea.Table);

            _fingers.Press(Finger, _six, Vector2.zero);
            _fingers.Release(Finger, OnTheTable, 1f);

            Assert.That(_done, Is.Empty);
        }

        [Test]
        public void CardDroppedBetweenNeighbours_LiesOnOneOfThem()
        {
            const float gap = CardWidth * 0.8f;
            var left = Spawn(EightOfHearts, new Vector2(-(CardWidth + gap) / 2f, 0f));
            var right = Spawn(NineOfSpades, new Vector2((CardWidth + gap) / 2f, 0f));

            Assert.That(_six.LiesOn(left) || _six.LiesOn(right), Is.True);
        }

        [Test]
        public void CardDroppedBetweenACardAndTheFreePlace_GoesToTheCloserOne([Values] bool closerToTheCard)
        {
            var neighbour = Spawn(EightOfHearts, new Vector2(-CardWidth * 0.7f, 0f));
            var freePlace = new Vector2(CardWidth * (closerToTheCard ? 0.8f : 0.6f), 0f);

            Assert.That(_six.LiesOn(neighbour, freePlace), Is.EqualTo(closerToTheCard));
        }

        [Test]
        public void DroppedCard_LiesOnTheNeighboursWhereTheyAreSeen()
        {
            const float seconds = 0.3f;
            var motion = new ManualMotionDispatcher();
            var left = Spawn(EightOfHearts, new Vector2(-CardWidth, 0f));
            var right = Spawn(NineOfSpades, new Vector2(CardWidth, 0f));
            _six.Place(new Vector2(-CardWidth, 0f), CardWidth, 0f);

            left.SlideTo(new Vector2(-CardWidth * 3f, 0f), CardWidth, 0f, seconds, motion.Scheduler);
            right.SlideTo(new Vector2(-CardWidth, 0f), CardWidth, 0f, seconds, motion.Scheduler);
            Assert.That(_six.LiesOn(left), Is.True);
            Assert.That(_six.LiesOn(right), Is.False);
            Assert.That(_six.DistanceTo(left), Is.LessThan(_six.DistanceTo(right)));
            motion.Update(seconds);

            Assert.That(_six.LiesOn(left), Is.False);
            Assert.That(_six.LiesOn(right), Is.True);
            Assert.That(_six.DistanceTo(right), Is.LessThan(_six.DistanceTo(left)));
        }

        private CardView Spawn(Card card, Vector2 position)
        {
            var view = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CardView>(CardPrefab));
            _spawned.Add(view);
            Show(view, card, position);
            return view;
        }

        private static void Show(CardView view, Card card, Vector2 position)
        {
            view.Show(new CardPlace(card, position, CardWidth), CardArea.Hand);
            view.Place(position, CardWidth, 0f);
        }
    }
}
