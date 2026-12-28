using System.Collections.Generic;
using System.Linq;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class PlayerPrefsProfileStoreTests
    {
        private static readonly string[] TextKeys = { "profile.nickname", "profile.coins" };
        private const string RatingKey = "profile.rating";

        private Dictionary<string, string> _textOutsideTheTest;
        private int? _ratingOutsideTheTest;

        [SetUp]
        public void SetUp()
        {
            _textOutsideTheTest = TextKeys.Where(PlayerPrefs.HasKey).ToDictionary(static key => key, PlayerPrefs.GetString);
            _ratingOutsideTheTest = PlayerPrefs.HasKey(RatingKey) ? PlayerPrefs.GetInt(RatingKey) : null;
            Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Clear();
            foreach (var (key, text) in _textOutsideTheTest)
            {
                PlayerPrefs.SetString(key, text);
            }

            if (_ratingOutsideTheTest is { } rating)
            {
                PlayerPrefs.SetInt(RatingKey, rating);
            }

            PlayerPrefs.Save();
        }

        [Test]
        public void SavedProfile_IsThereForTheNextLaunch()
        {
            new PlayerPrefsProfileStore().Save(new ProfileChanged("Guest 7", 5_000_000_000, 984, 3));

            var loaded = new PlayerPrefsProfileStore().Load();

            Assert.That((loaded.Nickname, loaded.Coins, loaded.Rating), Is.EqualTo(("Guest 7", 5_000_000_000L, 984)));
        }

        [Test]
        public void FirstLaunch_StartsAsANewPlayer()
        {
            var loaded = new PlayerPrefsProfileStore().Load();

            Assert.That((loaded.Nickname, loaded.Coins, loaded.Rating), Is.EqualTo(("Guest", 1000L, 1000)));
        }

        private static void Clear()
        {
            foreach (var key in TextKeys.Append(RatingKey))
            {
                PlayerPrefs.DeleteKey(key);
            }
        }
    }
}
