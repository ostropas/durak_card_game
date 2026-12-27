using System;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Gameplay.Match;
using Durak.Client.Root.Navigation;
using Durak.Client.UI.Windows;
using UnityEngine;

namespace Durak.Client.Gameplay.Leave
{
    public sealed class TableExit
    {
        private readonly IMatchModel _model;
        private readonly IMatchService _match;
        private readonly IWindowService _windows;
        private readonly ISceneNavigation _navigation;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public TableExit(IMatchModel model, IMatchService match, IWindowService windows, ISceneNavigation navigation, ILogger logger, IScopeLifetime lifetime)
        {
            _model = model;
            _match = match;
            _windows = windows;
            _navigation = navigation;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void LeaveOrAskFirst()
        {
            if (_model.State.CurrentValue is { IsFinished: false })
            {
                AskAsync().Forget();
                return;
            }

            _match.LeaveBeforeTheDeal();
            _navigation.OpenMainMenu();
        }

        private async UniTaskVoid AskAsync()
        {
            try
            {
                await _windows.OpenAsync<LeaveMatchPresenter>(_lifetime.Token);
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
