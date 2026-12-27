using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.SceneFlow;
using UnityEngine;

namespace Durak.Client.Root.Navigation
{
    // Lives in Root, because the scene that asks for a switch is gone before the switch ends.
    public sealed class SceneNavigation : ISceneNavigation
    {
        private readonly ISceneFlow _scenes;
        private readonly ILoadingScreen _loadingScreen;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;
        private Destination _wanted;
        private bool _switching;

        public SceneNavigation(ISceneFlow scenes, ILoadingScreen loadingScreen, ILogger logger, IScopeLifetime lifetime)
        {
            _scenes = scenes;
            _loadingScreen = loadingScreen;
            _logger = logger;
            _lifetime = lifetime;
        }

        private enum Destination
        {
            MainMenu,
            Gameplay
        }

        private enum Cover
        {
            None,
            Shade,
            LoadingScreen
        }

        public async UniTask LaunchAsync(IProgress<float> progress, CancellationToken cancellation)
        {
            _switching = true;
            try
            {
                await LoadWantedAsync(Cover.LoadingScreen, progress, cancellation);
            }
            finally
            {
                _switching = false;
            }
        }

        public void OpenMainMenu() => Open(Destination.MainMenu);

        public void OpenGameplay() => Open(Destination.Gameplay);

        // A scene can ask to leave while it is still opening: the running switch goes on to the last destination asked for.
        private void Open(Destination destination)
        {
            _wanted = destination;
            if (!_switching)
            {
                SwitchAsync().Forget();
            }
        }

        private async UniTaskVoid SwitchAsync()
        {
            _switching = true;
            try
            {
                await LoadWantedAsync(Cover.None, _loadingScreen, _lifetime.Token);
            }
            catch (OperationCanceledException) when (_lifetime.Token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
            finally
            {
                _switching = false;
            }
        }

        private async UniTask LoadWantedAsync(Cover cover, IProgress<float> progress, CancellationToken cancellation)
        {
            Destination opened;
            do
            {
                opened = _wanted;
                cover = await CoverAsync(cover, opened, cancellation);
                if (opened == _wanted)
                {
                    await Load(opened, progress, cancellation);
                }
            }
            while (opened != _wanted);

            _loadingScreen.Hide();
        }

        private async UniTask<Cover> CoverAsync(Cover cover, Destination destination, CancellationToken cancellation)
        {
            if (cover == Cover.LoadingScreen)
            {
                return cover;
            }

            if (destination == Destination.MainMenu)
            {
                _loadingScreen.Show();
                return Cover.LoadingScreen;
            }

            if (cover == Cover.None)
            {
                await _loadingScreen.DarkenAsync(cancellation);
            }

            return Cover.Shade;
        }

        private UniTask Load(Destination destination, IProgress<float> progress, CancellationToken cancellation) => destination switch
        {
            Destination.MainMenu => _scenes.GoToMainMenu(progress, cancellation),
            Destination.Gameplay => _scenes.GoToGameplay(progress, cancellation),
            _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, null)
        };
    }
}
