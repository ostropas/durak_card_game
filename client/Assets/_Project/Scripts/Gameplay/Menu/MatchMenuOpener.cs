using System;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Gameplay.Menu
{
    public sealed class MatchMenuOpener : IInitializable
    {
        private readonly UiButton _button;
        private readonly IWindowService _windows;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public MatchMenuOpener(UiButton button, IWindowService windows, ILogger logger, IScopeLifetime lifetime)
        {
            _button = button;
            _windows = windows;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _button.Clicked
                .Subscribe(this, static (_, opener) => opener.OpenAsync().Forget())
                .AddTo(_lifetime);

        private async UniTaskVoid OpenAsync()
        {
            try
            {
                await _windows.OpenAsync<MatchMenuPresenter>(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }
    }
}
