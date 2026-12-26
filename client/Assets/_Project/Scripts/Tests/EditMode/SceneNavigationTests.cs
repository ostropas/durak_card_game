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
        public void Open_CoversTheSwitchWithTheLoadingScreen()
        {
            _navigation.OpenGameplay();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "gameplay" }));
            _scenes.FinishLoading();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "gameplay", "hide" }));

            _navigation.OpenMainMenu();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "gameplay", "hide", "show", "main menu", "hide" }));
        }

        [Test]
        public void SecondTap_DuringTheSwitch_LoadsNothingTwice()
        {
            _navigation.OpenGameplay();
            _navigation.OpenGameplay();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "gameplay", "hide" }));
        }

        [Test]
        public void AnotherDestination_DuringTheSwitch_IsOpenedAfterIt()
        {
            _navigation.OpenGameplay();
            _navigation.OpenMainMenu();
            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "gameplay" }));
            _scenes.FinishLoading();
            _scenes.FinishLoading();

            Assert.That(_scenes.Steps, Is.EqualTo(new[] { "show", "gameplay", "main menu", "hide" }));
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
        public void FailedSwitch_IsLogged()
        {
            _navigation.OpenGameplay();

            _scenes.FailLoading(new InvalidOperationException("no scene"));

            Assert.That(_log.Messages, Is.EqualTo(new[] { "no scene" }));
        }

        private sealed class SlowScenes : ISceneFlow, ILoadingScreen
        {
            public readonly List<string> Steps = new();

            private UniTaskCompletionSource _loading;

            public UniTask GoToMainMenu(IProgress<float> progress, CancellationToken cancellation) => Load("main menu");

            public UniTask GoToGameplay(IProgress<float> progress, CancellationToken cancellation) => Load("gameplay");

            public void Show() => Steps.Add("show");

            public void Hide() => Steps.Add("hide");

            public void Report(float value)
            {
            }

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
