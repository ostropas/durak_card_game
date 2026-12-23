using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Root.Navigation;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Home
{
    public sealed class HomePresenter : IInitializable
    {
        private readonly IHomeView _view;
        private readonly IConnectionStatusModel _connection;
        private readonly ISceneNavigation _navigation;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public HomePresenter(IHomeView view, IConnectionStatusModel connection, ISceneNavigation navigation, ILogger logger, IScopeLifetime lifetime)
        {
            _view = view;
            _connection = connection;
            _navigation = navigation;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _connection.Status
                .Subscribe(_view, static (status, view) => view.ShowQuickMatch(Caption(status), status == ConnectionStatus.Connected))
                .AddTo(_lifetime);

            _view.QuickMatchClicked
                .Subscribe(_navigation, static (_, navigation) => navigation.OpenGameplay())
                .AddTo(_lifetime);

            _view.ChangeRulesClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HomePresenter), "Match rules are not implemented yet"))
                .AddTo(_lifetime);
        }

        private static string Caption(ConnectionStatus status) => status switch
        {
            ConnectionStatus.Connected => "Throw-in · 2 players",
            ConnectionStatus.Connecting => "Connecting...",
            ConnectionStatus.Retrying => "No connection. Retrying...",
            ConnectionStatus.SignInFailed => "Can't sign in. Restart the game",
            ConnectionStatus.UpdateRequired => "Update the game to play",
            ConnectionStatus.SignedInElsewhere => "Signed in on another device",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
    }
}
