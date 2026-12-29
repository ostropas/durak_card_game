using System;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Localization;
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
        private readonly ITexts _texts;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public HomePresenter(
            IHomeView view,
            IConnectionStatusModel connection,
            OpponentSearch search,
            ITexts texts,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _view = view;
            _connection = connection;
            _search = search;
            _texts = texts;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _view.PlayOpening();

            _connection.Status
                .CombineLatest(_texts.Language, static (status, _) => status)
                .Subscribe(this, static (status, presenter) => presenter.ShowQuickMatch(status))
                .AddTo(_lifetime);

            _view.QuickMatchClicked
                .Subscribe(_search, static (_, search) => search.Start())
                .AddTo(_lifetime);

            _view.ChangeRulesClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HomePresenter), "Match rules are not implemented yet"))
                .AddTo(_lifetime);
        }

        private void ShowQuickMatch(ConnectionStatus status) =>
            _view.ShowQuickMatch(_texts.Get(Caption(status)), status == ConnectionStatus.Connected);

        private static TextId Caption(ConnectionStatus status) => status switch
        {
            ConnectionStatus.Connected => TextId.QuickMatchRules,
            ConnectionStatus.Connecting => TextId.Connecting,
            ConnectionStatus.Retrying => TextId.NoConnectionRetrying,
            ConnectionStatus.SignInFailed => TextId.SignInFailed,
            ConnectionStatus.UpdateRequired => TextId.UpdateRequired,
            ConnectionStatus.SignedInElsewhere => TextId.SignedInElsewhere,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
        };
    }
}
