using System;
using System.Linq;
using System.Text.RegularExpressions;
using Durak.Client.Infrastructure.Localization;
using NUnit.Framework;
using TMPro;
using Unity.Localization;
using Unity.Localization.Editor;
using UnityEditor;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TextsTableTests
    {
        private static readonly Regex Placeholder = new(@"\{\d+");

        private ResourceTableCollection _texts;
        private Locale[] _locales;

        [SetUp]
        public void SetUp()
        {
            _texts = LocalizationEditorSettings.GetCollection(LocalizedTexts.Table);
            _locales = LocalizationEditorSettings.ActiveSettings.AvailableLocales.ToArray();
        }

        [Test]
        public void EveryTextId_IsAKeyOfTheTable() =>
            Assert.That(Enum.GetNames(typeof(TextId)), Is.SubsetOf(_texts.SharedData.Entries.Select(entry => entry.Key)));

        [Test]
        public void EveryKey_IsTranslatedInEveryLanguage()
        {
            Assert.That(_locales, Has.Length.GreaterThan(1));
            foreach (var locale in _locales)
            {
                foreach (var entry in _texts.SharedData.Entries)
                {
                    Assert.That(TextOf(locale, entry.Key), Is.Not.Null.And.Not.Empty, locale.Code + " " + entry.Key);
                }
            }
        }

        [Test]
        public void EveryTranslation_KeepsThePlaceholders()
        {
            foreach (var entry in _texts.SharedData.Entries)
            {
                var expected = PlaceholdersOf(TextOf(_locales[0], entry.Key));
                foreach (var locale in _locales)
                {
                    Assert.That(PlaceholdersOf(TextOf(locale, entry.Key)), Is.EqualTo(expected), locale.Code + " " + entry.Key);
                }
            }
        }

        [Test]
        public void OnlyTextsWithPlaceholders_AreSmart()
        {
            var withPlaceholders = _texts.SharedData.Entries
                .Where(entry => PlaceholdersOf(TextOf(_locales[0], entry.Key)).Length > 0)
                .Select(entry => entry.Key)
                .ToArray();

            Assert.That(withPlaceholders, Is.Not.Empty);
            Assert.That(_texts.SharedData.Entries.Where(entry => entry.IsSmart).Select(entry => entry.Key), Is.EquivalentTo(withPlaceholders));
        }

        [Test]
        public void EveryGameFont_HasEveryCharacterOfTheTexts()
        {
            var characters = _locales
                .SelectMany(locale => _texts.SharedData.Entries.Select(entry => TextOf(locale, entry.Key)))
                .SelectMany(text => text)
                .Where(character => !char.IsControl(character))
                .Distinct()
                .ToArray();
            var fonts = AssetDatabase.FindAssets("t:" + nameof(TMP_FontAsset), new[] { "Assets/_Project" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();

            Assert.That(characters, Is.Not.Empty);
            Assert.That(fonts, Is.Not.Empty);
            foreach (var font in fonts)
            {
                Assert.That(characters.Where(character => !font.HasCharacter(character)), Is.Empty, font.name);
            }
        }

        private string TextOf(Locale locale, string key) => _texts.GetTable(locale.Code).GetEntry<StringEntry>(key)?.Value;

        private static string[] PlaceholdersOf(string text) =>
            Placeholder.Matches(text).Select(match => match.Value).Distinct().OrderBy(value => value).ToArray();
    }
}
