using System.IO;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class JsonProfileStoreTests
    {
        private string _path;
        private JsonProfileStore _store;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            _store = new JsonProfileStore(_path, new Logger(new RecordingLogHandler()));
        }

        [TearDown]
        public void TearDown() => File.Delete(_path);

        [Test]
        public void SavedProfile_IsThereForTheNextLaunch()
        {
            _store.Save(new ProfileChanged("Guest 6", 1000, 1000, 2));
            _store.Save(new ProfileChanged("Guest 7", 5_000_000_000, 984, 3, AvatarId.Countess));

            var loaded = new JsonProfileStore(_path, new Logger(new RecordingLogHandler())).Load();

            Assert.That((loaded.Nickname, loaded.Coins, loaded.Rating, loaded.Avatar), Is.EqualTo(("Guest 7", 5_000_000_000L, 984, AvatarId.Countess)));
        }

        [Test]
        public void CrystalsAndLooks_AreThereForTheNextLaunch()
        {
            _store.Save(new ProfileChanged("Guest 7", 1000, 984, 3, AvatarId.Lady, 5_000_000_001, LookId.OnyxBack, LookId.WineFelt));

            var loaded = _store.Load();

            Assert.That((loaded.Crystals, loaded.CardBack, loaded.Felt), Is.EqualTo((5_000_000_001L, LookId.OnyxBack, LookId.WineFelt)));
        }

        [Test]
        public void FileOfAnOlderVersion_HasTheLooksEveryPlayerHas()
        {
            File.WriteAllText(_path, "{\"nickname\":\"Guest 7\",\"coins\":350,\"rating\":984,\"avatar\":2}");

            var loaded = _store.Load();

            Assert.That((loaded.Nickname, loaded.Coins), Is.EqualTo(("Guest 7", 350L)));
            Assert.That((loaded.Crystals, loaded.CardBack, loaded.Felt), Is.EqualTo((0L, LookId.EmeraldBack, LookId.GreenFelt)));
        }

        [Test]
        public void ClearedProfile_StartsAsANewPlayer()
        {
            _store.Save(new ProfileChanged("Guest 7", 350, 984, 3));

            _store.Clear();

            AssertNewPlayer();
        }

        [Test]
        public void FirstLaunch_StartsAsANewPlayer() => AssertNewPlayer();

        [TestCase("")]
        [TestCase("{\"nickname\":\"Gue")]
        public void BrokenFile_StartsAsANewPlayer(string content)
        {
            File.WriteAllText(_path, content);

            AssertNewPlayer();
        }

        private void AssertNewPlayer()
        {
            var loaded = _store.Load();
            Assert.That((loaded.Nickname, loaded.Coins, loaded.Rating), Is.EqualTo(("Guest", 1000L, 1000)));
        }
    }
}
