using Durak.Client.UI.Theme;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class UiThemeTests
    {
        private UiTheme _theme;

        [SetUp]
        public void SetUp() => _theme = ScriptableObject.CreateInstance<UiTheme>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_theme);

        [Test]
        public void TryGet_ReturnsTheColourThatWasSet()
        {
            var gold = new Color(0.9f, 0.8f, 0.4f, 1f);
            _theme.Set(ThemeColor.Gold, gold);

            Assert.That(_theme.TryGet(ThemeColor.Gold, out var color), Is.True);
            Assert.That(color, Is.EqualTo(gold));
        }

        [Test]
        public void Set_Twice_KeepsTheLatestColour()
        {
            _theme.Set(ThemeColor.Red, Color.red);
            var darkerRed = new Color(0.8f, 0.1f, 0.15f, 1f);

            _theme.Set(ThemeColor.Red, darkerRed);

            Assert.That(_theme.TryGet(ThemeColor.Red, out var color), Is.True);
            Assert.That(color, Is.EqualTo(darkerRed));
        }

        [Test]
        public void TryGet_UnknownToken_ReturnsFalse()
        {
            _theme.Set(ThemeColor.Gold, Color.yellow);

            Assert.That(_theme.TryGet(ThemeColor.Muted, out _), Is.False);
        }
    }
}
