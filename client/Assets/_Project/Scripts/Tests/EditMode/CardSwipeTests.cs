using Durak.Client.Gameplay.Cards;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class CardSwipeTests
    {
        private const float CardHeight = 400f;
        private const float Slow = 1f;
        private const float Quick = 0.15f;

        [TestCase(0f, 210f, Slow, SwipeReach.Table, TestName = "Lifted by half of itself")]
        [TestCase(0f, 210f, Quick, SwipeReach.Table, TestName = "Lifted quickly")]
        [TestCase(0f, 190f, Slow, SwipeReach.Hand, TestName = "Lifted by less")]
        [TestCase(0f, 120f, Quick, SwipeReach.FlickedUp, TestName = "Flicked up")]
        [TestCase(0f, 40f, Quick, SwipeReach.Hand, TestName = "Flicked too short")]
        [TestCase(200f, 120f, Quick, SwipeReach.Hand, TestName = "Flicked aside")]
        [TestCase(0f, -300f, Quick, SwipeReach.Hand, TestName = "Flicked down")]
        public void Reach_TellsACardOverTheTableFromAFlickAndASlip(float right, float up, float seconds, SwipeReach expected) =>
            Assert.That(CardSwipe.Reach(new Vector2(right, up), seconds, CardHeight), Is.EqualTo(expected));
    }
}
