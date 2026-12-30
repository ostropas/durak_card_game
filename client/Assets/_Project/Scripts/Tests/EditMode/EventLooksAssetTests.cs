using System;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.MainMenu.Events;
using Durak.Contracts;
using NUnit.Framework;
using UnityEditor;

namespace Durak.Client.Tests.EditMode
{
    public sealed class EventLooksAssetTests
    {
        private EventLooks _looks;

        [SetUp]
        public void SetUp() => _looks = AssetDatabase.LoadAssetAtPath<EventLooks>("Assets/_Project/Configs/UI/EventLooks.asset");

        [Test]
        public void EveryTheme_HasItsOwnPicture([Values] EventTheme theme) =>
            Assert.That(_looks.Get(theme).Picture.name, Is.EqualTo($"EventPicture_{theme}"));

        [TestCase(EventTheme.Special, TextId.SpecialEvent)]
        [TestCase(EventTheme.Weekend, TextId.WeekendTable)]
        [TestCase(EventTheme.Blitz, TextId.BlitzTable)]
        [TestCase(EventTheme.HappyHour, TextId.HappyHour)]
        public void ATheme_HasItsOwnName(EventTheme theme, TextId expected) => Assert.That(_looks.Get(theme).Name, Is.EqualTo(expected));

        [Test]
        public void ThemeOfANewerServer_LooksLikeASpecialEvent()
        {
            var unknown = (EventTheme)Enum.GetValues(typeof(EventTheme)).Length;

            Assert.That(_looks.Get(unknown), Is.EqualTo(_looks.Get(EventTheme.Special)));
        }
    }
}
