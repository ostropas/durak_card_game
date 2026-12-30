using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ProfileSyncTests
    {
        private static readonly ProfileChanged Stored = new("Guest 1", 1250, 1080, 7, AvatarId.Lady);

        private FakeRealtimeClient _client;
        private FakeProfileStore _store;
        private ProfileModel _profile;
        private WalletModel _wallet;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _client = new FakeRealtimeClient();
            _store = new FakeProfileStore(Stored);
            _profile = new ProfileModel();
            _wallet = new WalletModel();
            _lifetime = new ScopeLifetime();
            new ProfileSync(_client, _store, _profile, _wallet, _lifetime).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _profile.Dispose();
            _wallet.Dispose();
        }

        [Test]
        public void Launch_ShowsTheStoredProfileBeforeTheServerAnswers()
        {
            Assert.That(Shown, Is.EqualTo(("Guest 1", 1250L, 1080)));
            Assert.That(_profile.Profile.CurrentValue.Avatar, Is.EqualTo(AvatarId.Lady));
            Assert.That(_store.Saved, Is.Empty);
        }

        [Test]
        public void ServersProfile_IsShownAndStored()
        {
            var changed = new ProfileChanged("Alice", 1300, 1096, 8, AvatarId.Dancer);

            _client.Receive(MessageType.ProfileChanged, changed);

            Assert.That(Shown, Is.EqualTo(("Alice", 1300L, 1096)));
            Assert.That(_profile.Profile.CurrentValue.Avatar, Is.EqualTo(AvatarId.Dancer));
            Assert.That(_store.Saved, Is.EqualTo(new[] { changed }));
        }

        [Test]
        public void CrystalsAndLooksOfTheServer_AreShown()
        {
            _client.Receive(
                MessageType.ProfileChanged,
                new ProfileChanged("Alice", 1300, 1096, 8, AvatarId.Dancer, 340, LookId.OnyxBack, LookId.WineFelt));

            Assert.That(_wallet.Crystals.CurrentValue, Is.EqualTo(340));
            var profile = _profile.Profile.CurrentValue;
            Assert.That((profile.CardBack, profile.Felt), Is.EqualTo((LookId.OnyxBack, LookId.WineFelt)));
        }

        [Test]
        public void FirstProfileOfTheServer_ReplacesAStoredOneWithAHigherVersion()
        {
            _client.Receive(MessageType.ProfileChanged, new ProfileChanged("Guest 2", 1000, 1000));

            Assert.That(Shown, Is.EqualTo(("Guest 2", 1000L, 1000)));
        }

        [Test]
        public void ProfileOvertakenByANewerOne_IsDropped()
        {
            var newer = new ProfileChanged("Guest 1", 1300, 1096, 8);
            _client.Receive(MessageType.ProfileChanged, newer);

            _client.Receive(MessageType.ProfileChanged, new ProfileChanged("Guest 1", 1250, 1080, 7));

            Assert.That(Shown, Is.EqualTo(("Guest 1", 1300L, 1096)));
            Assert.That(_store.Saved, Is.EqualTo(new[] { newer }));
        }

        private (string Name, long Coins, int Rating) Shown =>
            (_profile.Profile.CurrentValue.Name, _wallet.Coins.CurrentValue, _profile.Profile.CurrentValue.Rating);
    }
}
