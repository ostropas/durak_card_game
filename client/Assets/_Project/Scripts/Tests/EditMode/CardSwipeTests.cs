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

        [TestCase(0f, 210f, Slow, true, TestName = "Lifted by half of itself")]
        [TestCase(0f, 190f, Slow, false, TestName = "Lifted by less")]
        [TestCase(0f, 120f, Quick, true, TestName = "Flicked up")]
        [TestCase(0f, 40f, Quick, false, TestName = "Flicked too short")]
        [TestCase(200f, 120f, Quick, false, TestName = "Flicked aside")]
        [TestCase(0f, -300f, Quick, false, TestName = "Flicked down")]
        public void Release_PlaysOnlyACardThatWentToTheTable(float right, float up, float seconds, bool expected) =>
            Assert.That(CardSwipe.ReachesTable(new Vector2(right, up), seconds, CardHeight), Is.EqualTo(expected));
    }
}
