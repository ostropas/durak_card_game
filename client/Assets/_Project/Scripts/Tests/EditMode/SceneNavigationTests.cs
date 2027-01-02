using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.Root.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace Durak.Client.Tests.EditMode
{
    public sealed class SceneNavigationTests
    {
        private SlowScenes _scenes;
        private RecordingLogHandler _log;
        private ScopeLifetime _lifetime;
        private SceneNavigation _navigation;

        [SetUp]
        public void SetUp()
        {
            _scenes = new SlowScenes();
            _log = new RecordingLogHandler();
            _lifetime = new ScopeLifetime();
            _navigation = new SceneNavigation(_scenes, _scenes, new Logger(_log), _lifetime);
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [Test]
        public void MainMenu_OpensUnderTheLoadingScreen()
        {
            _navigation.OpenMainMenu();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu" }));
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu", "hide" }));
        }

        [Test]
        public void Table_OpensOnceTheScreenIsDark()
        {
            _navigation.OpenGameplay();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken" }));
            _scenes.FinishDarkening();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "gameplay" }));
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "gameplay", "hide" }));
        }

        [Test]
        public void SecondTap_WhileTheScreenDarkens_DarkensNothingTwice()
        {
            _navigation.OpenGameplay();
            _navigation.OpenGameplay();
            _scenes.FinishDarkening();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "gameplay", "hide" }));
        }

        [Test]
        public void MainMenuAskedForWhileTheScreenDarkens_OpensUnderTheLoadingScreen()
        {
            _navigation.OpenGameplay();
            _navigation.OpenMainMenu();
            _scenes.FinishDarkening();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "show", "main menu" }));
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "show", "main menu", "hide" }));
        }

        [Test]
        public void MainMenuAskedForWhileTheTableLoads_OpensUnderTheLoadingScreen()
        {
            _navigation.OpenGameplay();
            _scenes.FinishDarkening();
            _navigation.OpenMainMenu();
            _scenes.FinishLoading();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "gameplay", "show", "main menu" }));
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "darken", "gameplay", "show", "main menu", "hide" }));
        }

        [Test]
        public void SecondTap_DuringTheSwitch_LoadsNothingTwice()
        {
            _navigation.OpenMainMenu();
            _navigation.OpenMainMenu();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu", "hide" }));
        }

        [Test]
        public void AnotherDestination_DuringTheSwitch_IsOpenedAfterIt()
        {
            _navigation.OpenMainMenu();
            _navigation.OpenGameplay();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu" }));
            _scenes.FinishLoading();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu", "gameplay", "hide" }));
        }

        [Test]
        public void TableAskedForDuringTheLaunch_IsOpenedAfterTheMainMenu()
        {
            _navigation.LaunchAsync(_scenes, CancellationToken.None).Forget();

            _navigation.OpenGameplay();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "main menu" }));
            _scenes.FinishLoading();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "main menu", "gameplay", "hide" }));
        }

        [Test]
        public void SwitchAfterTheLaunch_IsStarted()
        {
            _navigation.LaunchAsync(_scenes, CancellationToken.None).Forget();
            _scenes.FinishLoading();

            _navigation.OpenGameplay();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "main menu", "hide", "darken" }));
        }

        [Test]
        public void SwitchAfterAFinishedOne_IsStarted()
        {
            _navigation.OpenMainMenu();
            _scenes.FinishLoading();

            _navigation.OpenGameplay();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu", "hide", "darken" }));
        }

        [Test]
        public void FailedSwitch_IsLogged()
        {
            _navigation.OpenMainMenu();

            _scenes.FailLoading(new InvalidOperationException("no scene"));

            Assert.That(_log.Messages, Is.EqualTo(new[] { "no scene" }));
        }

        [Test]
        public void SwitchAfterAFailedOne_IsStarted()
        {
            _navigation.OpenMainMenu();
            _scenes.FailLoading(new InvalidOperationException("no scene"));

            _navigation.OpenMainMenu();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "main menu", "show", "main menu" }));
        }

        private sealed class SlowScenes : ISceneFlow, ILoadingScreen
        {
            public readonly List<string> Steps = new();

            private UniTaskCompletionSource _loading;
            private UniTaskCompletionSource _darkening;

            public UniTask GoToMainMenu(IProgress<float> progress, CancellationToken cancellation) => Load("main menu");

            public UniTask GoToGameplay(IProgress<float> progress, CancellationToken cancellation) => Load("gameplay");

            public UniTask ShowLaunchAsync(CancellationToken cancellation) => throw new NotSupportedException();

            public void Show() => Steps.Add("show");

            public UniTask DarkenAsync(CancellationToken cancellation)
            {
                Steps.Add("darken");
                _darkening = new UniTaskCompletionSource();
                return _darkening.Task;
            }

            public void Hide() => Steps.Add("hide");

            public void Report(float value)
            {
            }

            public void FinishDarkening() => _darkening.TrySetResult();

            public void FinishLoading() => _loading.TrySetResult();

            public void FailLoading(Exception exception) => _loading.TrySetException(exception);

            private UniTask Load(string scene)
            {
                Steps.Add(scene);
                _loading = new UniTaskCompletionSource();
                return _loading.Task;
            }
        }
    }
}
