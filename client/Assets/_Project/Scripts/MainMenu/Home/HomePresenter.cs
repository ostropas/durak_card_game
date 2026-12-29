using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Search;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Home
{
    public sealed class HomePresenter : IInitializable
    {
        private readonly IHomeView _view;
        private readonly IConnectionStatusModel _connection;
        private readonly OpponentSearch _search;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public HomePresenter(IHomeView view, IConnectionStatusModel connection, OpponentSearch search, ILogger logger, IScopeLifetime lifetime)
        {
            _view = view;
            _connection = connection;
            _search = search;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _view.PlayOpening();

            _connection.Status
                .Subscribe(_view, static (status, view) => view.ShowQuickMatch(Caption(status), status == ConnectionStatus.Connected))
                .AddTo(_lifetime);

            _view.QuickMatchClicked
                .Subscribe(_search, static (_, search) => search.Start())
                .AddTo(_lifetime);

            _view.ChangeRulesClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HomePresenter), "Match rules are not implemented yet"))
                .AddTo(_lifetime);
        }

        private static string Caption(ConnectionStatus status) => status switch
        {
            ConnectionStatus.Connected => "Throw-in + transfer · 2 players",
            ConnectionStatus.Connecting => "Connecting...",
            ConnectionStatus.Retrying => "No connection. Retrying...",
            ConnectionStatus.SignInFailed => "Can't sign in. Restart the game",
            ConnectionStatus.UpdateRequired => "Update the game to play",
            ConnectionStatus.SignedInElsewhere => "Signed in on another device",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
    }
}
