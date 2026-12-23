using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Durak.Client.Infrastructure.SceneFlow
{
    public sealed class SceneFlow : ISceneFlow
    {
        private readonly LifetimeScope _root;
        private readonly SceneCatalog _scenes;
        private AsyncOperationHandle<SceneInstance> _current;

        public SceneFlow(LifetimeScope root, SceneCatalog scenes)
        {
            _root = root;
            _scenes = scenes;
        }

        public UniTask GoToMainMenu(IProgress<float> progress, CancellationToken cancellation) =>
            Switch(_scenes.MainMenu, progress, cancellation);

        public UniTask GoToGameplay(IProgress<float> progress, CancellationToken cancellation) =>
            Switch(_scenes.Gameplay, progress, cancellation);

        private async UniTask Switch(AssetReference scene, IProgress<float> progress, CancellationToken cancellation)
        {
            if (_current.IsValid())
            {
                await Addressables.UnloadSceneAsync(_current).ToUniTask(cancellationToken: cancellation);
                await Resources.UnloadUnusedAssets().ToUniTask(cancellationToken: cancellation);
            }

            _current = Addressables.LoadSceneAsync(scene, LoadSceneMode.Additive);
            var instance = await _current.ToUniTask(progress, cancellationToken: cancellation);
            progress.Report(1f);
            SceneManager.SetActiveScene(instance.Scene);

            var scope = FindScope(instance.Scene);
            using (LifetimeScope.EnqueueParent(_root))
            {
                scope.Build();
            }
        }

        private static SceneLifetimeScope FindScope(Scene scene)
        {
            foreach (var gameObject in scene.GetRootGameObjects())
            {
                if (gameObject.TryGetComponent<SceneLifetimeScope>(out var scope))
                {
                    return scope;
                }
            }

            throw new InvalidOperationException($"Scene '{scene.name}' has no root GameObject with a {nameof(SceneLifetimeScope)}.");
        }
    }
}
