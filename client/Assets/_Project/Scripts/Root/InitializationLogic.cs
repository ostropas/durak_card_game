using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Progress;
using Durak.Client.Infrastructure.Initialization;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Root.Navigation;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Root
{
    public sealed class InitializationLogic : IAsyncStartable
    {
        private readonly IReadOnlyList<IInitializationStep> _steps;
        private readonly ILoadingScreen _loadingScreen;
        private readonly SceneNavigation _navigation;
        private readonly ILogger _logger;

        public InitializationLogic(
            IReadOnlyList<IInitializationStep> steps,
            ILoadingScreen loadingScreen,
            SceneNavigation navigation,
            ILogger logger)
        {
            _steps = steps;
            _loadingScreen = loadingScreen;
            _navigation = navigation;
            _logger = logger;
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            try
            {
                await Run(cancellation);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTask Run(CancellationToken cancellation)
        {
            var entrance = _loadingScreen.ShowLaunchAsync(cancellation);

            var stageCount = _steps.Count + 1f;
            for (var i = 0; i < _steps.Count; i++)
            {
                await _steps[i].Run(cancellation);
                _loadingScreen.Report((i + 1) / stageCount);
            }

            await entrance;
            var sceneProgress = new ProgressRange(_loadingScreen, _steps.Count / stageCount, 1f);
            await _navigation.LaunchAsync(sceneProgress, cancellation);
        }
    }
}
