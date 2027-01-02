using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Cheats;
using Durak.Client.MainMenu.Profile;
using Durak.Client.Root.Player;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class ProfileWindowTests
    {
        private FakeProfileView _view;
        private FakeProfileModel _profile;
        private FakeApiClient _api;
        private FakeConnectionStatus _connection;
        private FakeWindowService _windows;
        private RecordingLogHandler _log;
        private ProfilePresenter _presenter;
        private CompositeDisposable _untilClosed;

        [SetUp]
        public void SetUp()
        {
            _view = new FakeProfileView();
            _profile = new FakeProfileModel(new PlayerProfile("Guest 4821", AvatarId.Lady, 1040));
            _api = new FakeApiClient();
            _connection = new FakeConnectionStatus(ConnectionStatus.Connected);
            _windows = new FakeWindowService();
            _log = new RecordingLogHandler();
            _presenter = new ProfilePresenter(_view, _profile, _api, _connection, _windows, new Logger(_log));
            _untilClosed = new CompositeDisposable();
            _presenter.Open(_untilClosed);
        }

        [TearDown]
        public void TearDown() => _untilClosed.Dispose();

        [Test]
        public void Window_OpensWithTheCurrentProfile()
        {
            Assert.That((_view.Name, _view.Selected), Is.EqualTo(("Guest 4821", (AvatarId?)AvatarId.Lady)));
            Assert.That(_view.SaveEnabled, Is.True);
        }

        [Test]
        public void Save_SendsTheChoiceAndClosesOnceItIsStored()
        {
            _view.Typed.OnNext(" Alice ");
            _view.Avatars.OnNext(AvatarId.Dancer);

            _view.Save.OnNext(Unit.Default);

            Assert.That(_view.Selected, Is.EqualTo(AvatarId.Dancer));
            Assert.That(_api.Profiles, Is.EqualTo(new[] { new PublicProfile("Alice", AvatarId.Dancer) }));
            Assert.That(_windows.Closed, Is.Empty);
            _api.AcceptProfile();
            Assert.That(_windows.Closed, Is.EqualTo(new[] { typeof(ProfilePresenter) }));
        }

        [Test]
        public void ProfileThatArrivesWhileTheWindowIsOpen_FillsWhatThePlayerHasNotChanged()
        {
            _view.Avatars.OnNext(AvatarId.Dancer);

            _profile.Value.Value = new PlayerProfile("Guest 77", AvatarId.Captain, 1000);
            _view.Save.OnNext(Unit.Default);

            Assert.That((_view.Name, _view.Selected), Is.EqualTo(("Guest 77", (AvatarId?)AvatarId.Dancer)));
            Assert.That(_api.Profiles, Is.EqualTo(new[] { new PublicProfile("Guest 77", AvatarId.Dancer) }));
        }

        [Test]
        public void ProfileThatArrivesWhileTheWindowIsOpen_KeepsTheTypedName()
        {
            _view.Typed.OnNext("Alice");

            _profile.Value.Value = new PlayerProfile("Guest 77", AvatarId.Captain, 1000);
            _view.Save.OnNext(Unit.Default);

            Assert.That((_view.Name, _view.Selected), Is.EqualTo(("Guest 4821", (AvatarId?)AvatarId.Captain)));
            Assert.That(_api.Profiles, Is.EqualTo(new[] { new PublicProfile("Alice", AvatarId.Captain) }));
        }

        [Test]
        public void StoredProfile_CannotBeSavedAgainWhileTheWindowCloses()
        {
            _view.Save.OnNext(Unit.Default);

            _api.AcceptProfile();

            Assert.That(_view.SaveEnabled, Is.False);
        }

        [Test]
        public void Save_IsOfferedOnlyForANameWithinTheRules()
        {
            _view.Typed.OnNext("Al ");
            Assert.That(_view.SaveEnabled, Is.False);

            _view.Typed.OnNext("Ali");

            Assert.That(_view.SaveEnabled, Is.True);
        }

        [Test]
        public void Save_IsOfferedOnlyWhileConnected()
        {
            _connection.Value.Value = ConnectionStatus.Retrying;
            Assert.That(_view.SaveEnabled, Is.False);

            _connection.Value.Value = ConnectionStatus.Connected;

            Assert.That(_view.SaveEnabled, Is.True);
        }

        [Test]
        public void SecondTapWhileSaving_SendsNothing()
        {
            _view.Save.OnNext(Unit.Default);
            Assert.That(_view.SaveEnabled, Is.False);

            _view.Save.OnNext(Unit.Default);

            Assert.That(_api.Profiles, Has.Count.EqualTo(1));
        }

        [Test]
        public void FailedSave_IsShownAndCanBeRepeated()
        {
            _view.Save.OnNext(Unit.Default);

            _api.RefuseProfile();

            Assert.That((_view.Failed, _view.SaveEnabled), Is.EqualTo(((bool?)true, (bool?)true)));
            Assert.That(_windows.Closed, Is.Empty);
            Assert.That(_log.Messages, Has.Some.Contains("no such name"));

            _view.Save.OnNext(Unit.Default);

            Assert.That(_view.Failed, Is.False);
            Assert.That(_api.Profiles, Has.Count.EqualTo(2));
        }

        [Test]
        public void TheCheatsButton_IsShownInADevelopmentBuild_AndOpensTheirWindow()
        {
            Assert.That(_view.CheatsShown, Is.True);

            _view.Cheats.OnNext(Unit.Default);

            Assert.That(_windows.Opened, Is.EqualTo(new[] { typeof(CheatsPresenter) }));
        }

        [Test]
        public void WindowClosedWhileSaving_IsNotReportedAsAFailure()
        {
            _view.Save.OnNext(Unit.Default);

            _untilClosed.Dispose();

            Assert.That(_view.Failed, Is.False);
            Assert.That(_log.Messages, Is.Empty);
        }
    }
}
