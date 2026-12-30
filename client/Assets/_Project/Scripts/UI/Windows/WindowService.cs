using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Settings;
using LitMotion;
using R3;
using UnityEngine;
using ILogger = UnityEngine.ILogger;
using Object = UnityEngine.Object;
using VContainer;
using VContainer.Unity;

namespace Durak.Client.UI.Windows
{
    public sealed class WindowService : IWindowService, IInitializable, IDisposable
    {
        public const int FirstSortingOrder = 100;
        public const int SortingOrderStep = 10;

        private readonly Dictionary<Type, WindowDefinition> _definitions = new();
        private readonly Dictionary<Type, LoadedWindow> _loaded = new();
        private readonly List<LoadedWindow> _open = new();
        private readonly TransitionGate _transitions = new();
        private readonly IObjectResolver _resolver;
        private readonly IAssetProvider _assets;
        private readonly IAudioService _audio;
        private readonly IBackButton _backButton;
        private readonly ISettingsModel _settings;
        private readonly IMotionScheduler _motion;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;
        private readonly RectTransform _root;

        public WindowService(
            IReadOnlyList<WindowDefinition> definitions,
            IObjectResolver resolver,
            IAssetProvider assets,
            IAudioService audio,
            IBackButton backButton,
            ISettingsModel settings,
            IMotionScheduler motion,
            ILogger logger,
            IScopeLifetime lifetime,
            RectTransform root)
        {
            foreach (var definition in definitions)
            {
                if (!_definitions.TryAdd(definition.PresenterType, definition))
                {
                    throw new InvalidOperationException($"{definition.PresenterType.Name} already has a window registered.");
                }
            }

            _resolver = resolver;
            _assets = assets;
            _audio = audio;
            _backButton = backButton;
            _settings = settings;
            _motion = motion;
            _logger = logger;
            _lifetime = lifetime;
            _root = root;
        }

        private bool Animate => !_settings.PerformanceMode.CurrentValue;

        public void Initialize() =>
            _backButton.Pressed
                .Subscribe(this, static (_, windows) => windows.LogFailure(windows.CloseTopAsync()).Forget())
                .AddTo(_lifetime);

        public async UniTask OpenAsync<TPresenter>(CancellationToken cancellation) where TPresenter : IWindowPresenter
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, _lifetime.Token);
            var token = linked.Token;
            await _transitions.EnterAsync(token);
            try
            {
                var window = await LoadAsync(typeof(TPresenter), token);
                if (_open.Contains(window))
                {
                    return;
                }

                await ShowAsync(window, token);
            }
            finally
            {
                _transitions.Exit();
            }
        }

        public void Close<TPresenter>() where TPresenter : IWindowPresenter
        {
            if (_loaded.TryGetValue(typeof(TPresenter), out var window))
            {
                LogFailure(CloseAsync(window)).Forget();
            }
        }

        public void Dispose()
        {
            foreach (var window in _open)
            {
                window.UntilClosed.Dispose();
            }

            foreach (var window in _loaded.Values)
            {
                window.Scope.Dispose();
            }
        }

        private async UniTask<LoadedWindow> LoadAsync(Type presenterType, CancellationToken cancellation)
        {
            if (_loaded.TryGetValue(presenterType, out var loaded))
            {
                return loaded;
            }

            if (!_definitions.TryGetValue(presenterType, out var definition))
            {
                throw new InvalidOperationException($"No window is registered for {presenterType.Name}.");
            }

            var prefab = await _assets.LoadAsync<GameObject>(definition.Address, cancellation);
            cancellation.ThrowIfCancellationRequested();
            var instance = InstantiateInactive(prefab);
            try
            {
                _resolver.InjectGameObject(instance);
                if (!instance.TryGetComponent<WindowFrame>(out var frame))
                {
                    throw new InvalidOperationException($"{definition.Address} has no {nameof(WindowFrame)}.");
                }

                frame.HideImmediately();
                var (presenter, scope) = definition.Bind(_resolver, instance);
                loaded = new LoadedWindow(frame, presenter, scope);
                _loaded.Add(presenterType, loaded);
                return loaded;
            }
            catch
            {
                Object.DestroyImmediate(instance);
                throw;
            }
        }

        // Instantiated inactive, as VContainer's Instantiate does, so Awake runs only after injection.
        private GameObject InstantiateInactive(GameObject prefab)
        {
            var wasActive = prefab.activeSelf;
            using (new ObjectResolverUnityExtensions.PrefabDirtyScope(prefab))
            {
                prefab.SetActive(false);
                try
                {
                    return Object.Instantiate(prefab, _root);
                }
                finally
                {
                    prefab.SetActive(wasActive);
                }
            }
        }

        private async UniTask ShowAsync(LoadedWindow window, CancellationToken cancellation)
        {
            var order = _open.Count == 0 ? FirstSortingOrder : _open[^1].Frame.SortingOrder + SortingOrderStep;
            window.UntilClosed = new CompositeDisposable();
            _open.Add(window);
            try
            {
                window.Frame.CloseRequested
                    .Subscribe((Windows: this, Window: window), static (_, state) => state.Windows.LogFailure(state.Windows.CloseAsync(state.Window)).Forget())
                    .AddTo(window.UntilClosed);
                window.Presenter.Open(window.UntilClosed);
                _audio.Play(window.Frame.OpenSound);
                await window.Frame.ShowAsync(order, Animate, _motion, cancellation);
            }
            catch
            {
                _open.Remove(window);
                try
                {
                    window.UntilClosed.Dispose();
                }
                finally
                {
                    window.Frame.HideImmediately();
                }

                throw;
            }
        }

        private async UniTask CloseTopAsync()
        {
            await _transitions.EnterAsync(_lifetime.Token);
            try
            {
                if (_open.Count > 0 && _open[^1].Frame.IsClosable)
                {
                    await HideAsync(_open[^1]);
                }
            }
            finally
            {
                _transitions.Exit();
            }
        }

        private async UniTask CloseAsync(LoadedWindow window)
        {
            await _transitions.EnterAsync(_lifetime.Token);
            try
            {
                if (_open.Contains(window))
                {
                    await HideAsync(window);
                }
            }
            finally
            {
                _transitions.Exit();
            }
        }

        private async UniTaskVoid LogFailure(UniTask close)
        {
            try
            {
                await close;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTask HideAsync(LoadedWindow window)
        {
            _open.Remove(window);
            try
            {
                window.UntilClosed.Dispose();
            }
            finally
            {
                _audio.Play(window.Frame.CloseSound);
                await window.Frame.HideAsync(Animate, _motion, _lifetime.Token);
            }
        }

        private sealed class LoadedWindow
        {
            public LoadedWindow(WindowFrame frame, IWindowPresenter presenter, IDisposable scope)
            {
                Frame = frame;
                Presenter = presenter;
                Scope = scope;
            }

            public WindowFrame Frame { get; }
            public IWindowPresenter Presenter { get; }
            public IDisposable Scope { get; }
            public CompositeDisposable UntilClosed { get; set; }
        }
    }
}
