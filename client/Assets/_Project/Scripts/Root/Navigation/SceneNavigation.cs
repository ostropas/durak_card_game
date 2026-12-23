using System;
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
                _loadingScreen.Show();
                Destination opened;
                do
                {
                    opened = _wanted;
                    await Load(opened);
                }
                while (opened != _wanted);

                _loadingScreen.Hide();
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

        private UniTask Load(Destination destination) => destination switch
        {
            Destination.MainMenu => _scenes.GoToMainMenu(_loadingScreen, _lifetime.Token),
            Destination.Gameplay => _scenes.GoToGameplay(_loadingScreen, _lifetime.Token),
            _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, null)
        };
    }
}
