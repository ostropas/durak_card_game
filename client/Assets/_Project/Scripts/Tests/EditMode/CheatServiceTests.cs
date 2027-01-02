using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class CheatServiceTests
    {
        private FakeApiClient _api;
        private FakeGuestAccount _account;
        private FakeProfileStore _store;
        private ScopeLifetime _lifetime;
        private CheatService _cheats;

        [SetUp]
        public void SetUp()
        {
            _api = new FakeApiClient();
            _account = new FakeGuestAccount();
            _store = new FakeProfileStore(new ProfileChanged("Guest 7", 350, 984, 3));
            _lifetime = new ScopeLifetime();
            _cheats = new CheatService(_api, _account, _store, new Logger(new RecordingLogHandler()), _lifetime);
        }

        [TearDown]
        public void TearDown()
        {
            _lifetime.Dispose();
            _cheats.Dispose();
        }

        [Test]
        public void EveryCheat_ChangesOneThingUnderAnIdOfItsOwn()
        {
            _cheats.AddCoins(300);
            _cheats.AddCrystals(20);
            _cheats.SetRating(1450);

            Assert.That(
                _api.Cheats.Select(static cheat => (cheat.Coins, cheat.Crystals, cheat.Rating)),
                Is.EqualTo(new (int, int, int?)[] { (300, 0, null), (0, 20, null), (0, 0, 1450) }));
            Assert.That(_api.Cheats.Select(static cheat => cheat.Id), Is.Unique);
        }

        [Test]
        public void State_TellsWhatCameOfTheLastCheat()
        {
            _cheats.AddCoins(300);
            Assert.That(_cheats.State.CurrentValue, Is.EqualTo(CheatState.Sending));
            _api.RefuseOrder();
            Assert.That(_cheats.State.CurrentValue, Is.EqualTo(CheatState.Refused));

            _cheats.AddCoins(300);
            _api.LoseOrder();
            Assert.That(_cheats.State.CurrentValue, Is.EqualTo(CheatState.Unanswered));

            _cheats.AddCoins(300);
            _api.AcceptOrder();
            Assert.That(_cheats.State.CurrentValue, Is.EqualTo(CheatState.Ready));
        }

        [Test]
        public void Reset_ForgetsTheAccountAndItsProfile()
        {
            _cheats.ResetProgressAndQuit();

            Assert.That((_account.IsSignedOut, _store.IsCleared), Is.EqualTo((true, true)));
        }
    }
}
