using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using Durak.Client.Root;
using Durak.Client.Root.Navigation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class InitializationLogicTests
    {
        private List<string> _log;
        private FakeLoadingScreen _loadingScreen;
        private FakeSceneFlow _sceneFlow;
        private RecordingLogHandler _logHandler;
        private ScopeLifetime _lifetime;

        [SetUp]
        public void SetUp()
        {
            _log = new List<string>();
            _loadingScreen = new FakeLoadingScreen(_log);
            _sceneFlow = new FakeSceneFlow(_log);
            _logHandler = new RecordingLogHandler();
            _lifetime = new ScopeLifetime();
        }

        [TearDown]
        public void TearDown() => _lifetime.Dispose();

        [UnityTest]
        public IEnumerator StartAsync_RunsStepsInOrder_ThenOpensMainMenu_ThenHidesScreen() => UniTask.ToCoroutine(async () =>
        {
            var logic = CreateLogic(new RecordingStep("first", _log), new RecordingStep("second", _log));

            await logic.StartAsync(CancellationToken.None);

            Assert.That(_log, Is.EqualTo(new[] { "launch", "first", "second", "main menu", "hide" }));
        });

        [UnityTest]
        public IEnumerator StartAsync_ReportsStepProgress_ThenScalesSceneProgressIntoLastStage() => UniTask.ToCoroutine(async () =>
        {
            _sceneFlow.ProgressToReport = new[] { 0f, 0.5f, 1f };
            var logic = CreateLogic(new RecordingStep("first", _log), new RecordingStep("second", _log));

            await logic.StartAsync(CancellationToken.None);

            var expected = new[] { 1f / 3f, 2f / 3f, 2f / 3f, 5f / 6f, 1f };
            Assert.That(_loadingScreen.Progress, Is.EqualTo(expected).Within(1e-5f));
        });

        [UnityTest]
        public IEnumerator StartAsync_WhenTheStepsEndFirst_OpensMainMenuOnceThePicturesAreIn() => UniTask.ToCoroutine(async () =>
        {
            var pictures = new UniTaskCompletionSource();
            _loadingScreen.Pictures = pictures.Task;
            var start = CreateLogic(new RecordingStep("first", _log)).StartAsync(CancellationToken.None);
            Assert.That(_log, Is.EqualTo(new[] { "launch", "first" }));

            pictures.TrySetResult();
            await start;

            Assert.That(_log, Is.EqualTo(new[] { "launch", "first", "main menu", "hide" }));
        });

        [UnityTest]
        public IEnumerator StartAsync_WhenStepFails_LogsException_AndStopsBeforeMainMenu() => UniTask.ToCoroutine(async () =>
        {
            var failure = new InvalidOperationException("catalog missing");
            var logic = CreateLogic(new RecordingStep("first", _log), new FailingStep(failure), new RecordingStep("third", _log));

            await logic.StartAsync(CancellationToken.None);

            Assert.That(_logHandler.Exceptions, Is.EqualTo(new[] { failure }));
            Assert.That(_log, Is.EqualTo(new[] { "launch", "first" }));
        });

        [UnityTest]
        public IEnumerator StartAsync_WhenRootIsCancelled_DoesNotLog() => UniTask.ToCoroutine(async () =>
        {
            using var cancellation = new CancellationTokenSource();
            var logic = CreateLogic(new CancellingStep(cancellation), new RecordingStep("second", _log));

            await logic.StartAsync(cancellation.Token);

            Assert.That(_logHandler.Exceptions, Is.Empty);
            Assert.That(_log, Is.EqualTo(new[] { "launch" }));
        });

        [UnityTest]
        public IEnumerator StartAsync_WhenStepCancelsOnItsOwn_LogsIt() => UniTask.ToCoroutine(async () =>
        {
            var logic = CreateLogic(new FailingStep(new OperationCanceledException("connect timed out")));

            await logic.StartAsync(CancellationToken.None);

            Assert.That(_logHandler.Exceptions, Has.Exactly(1).InstanceOf<OperationCanceledException>());
        });

        private InitializationLogic CreateLogic(params IInitializationStep[] steps)
        {
            var logger = new Logger(_logHandler);
            return new InitializationLogic(steps, _loadingScreen, new SceneNavigation(_sceneFlow, _loadingScreen, logger, _lifetime), logger);
        }

        private sealed class RecordingStep : IInitializationStep
        {
            private readonly string _name;
            private readonly List<string> _log;

            public RecordingStep(string name, List<string> log)
            {
                _name = name;
                _log = log;
            }

            public UniTask Run(CancellationToken cancellation)
            {
                _log.Add(_name);
                return UniTask.CompletedTask;
            }
        }

        private sealed class CancellingStep : IInitializationStep
        {
            private readonly CancellationTokenSource _source;

            public CancellingStep(CancellationTokenSource source) => _source = source;

            public UniTask Run(CancellationToken cancellation)
            {
                _source.Cancel();
                cancellation.ThrowIfCancellationRequested();
                return UniTask.CompletedTask;
            }
        }

        private sealed class FailingStep : IInitializationStep
        {
            private readonly Exception _exception;

            public FailingStep(Exception exception) => _exception = exception;

            public async UniTask Run(CancellationToken cancellation)
            {
                await UniTask.CompletedTask;
                throw _exception;
            }
        }

        private sealed class FakeSceneFlow : ISceneFlow
        {
            private readonly List<string> _log;

            public FakeSceneFlow(List<string> log) => _log = log;

            public float[] ProgressToReport { get; set; } = Array.Empty<float>();

            public UniTask GoToGameplay(IProgress<float> progress, CancellationToken cancellation)
            {
                _log.Add("gameplay");
                return UniTask.CompletedTask;
            }

            public UniTask GoToMainMenu(IProgress<float> progress, CancellationToken cancellation)
            {
                _log.Add("main menu");
                foreach (var value in ProgressToReport)
                {
                    progress.Report(value);
                }

                return UniTask.CompletedTask;
            }
        }

        private sealed class FakeLoadingScreen : ILoadingScreen
        {
            private readonly List<string> _log;

            public FakeLoadingScreen(List<string> log) => _log = log;

            public List<float> Progress { get; } = new();

            public UniTask Pictures { get; set; } = UniTask.CompletedTask;

            public UniTask ShowLaunchAsync(CancellationToken cancellation)
            {
                _log.Add("launch");
                return Pictures;
            }

            public void Show() => _log.Add("show");

            public UniTask DarkenAsync(CancellationToken cancellation) => UniTask.CompletedTask;

            public void Hide() => _log.Add("hide");

            public void Report(float value) => Progress.Add(value);
        }

        private sealed class RecordingLogHandler : ILogHandler
        {
            public List<Exception> Exceptions { get; } = new();

            public void LogFormat(LogType logType, Object context, string format, params object[] args)
            {
            }

            public void LogException(Exception exception, Object context) => Exceptions.Add(exception);
        }
    }
}
