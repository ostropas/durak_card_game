using System;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Navigation;
using Durak.Client.UI.Windows;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Return
{
    public sealed class ReturnToMatchOpener : IInitializable
    {
        private readonly InterruptedMatch _match;
        private readonly IWindowService _windows;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public ReturnToMatchOpener(InterruptedMatch match, IWindowService windows, ILogger logger, IScopeLifetime lifetime)
        {
            _match = match;
            _windows = windows;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _match.Id
                .Where(static id => id != null)
                .Subscribe(this, static (_, opener) => opener.OpenAsync().Forget())
                .AddTo(_lifetime);

            Disposable.Create(_match, static match => match.Settle()).AddTo(_lifetime);
        }

        private async UniTaskVoid OpenAsync()
        {
            try
            {
                await _windows.OpenAsync<ReturnToMatchPresenter>(_lifetime.Token);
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
