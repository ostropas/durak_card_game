using Durak.Client.Core.Lifetime;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Home
{
    public sealed class HomePresenter : IInitializable
    {
        private readonly IHomeView _view;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public HomePresenter(IHomeView view, ILogger logger, IScopeLifetime lifetime)
        {
            _view = view;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _view.QuickMatchClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HomePresenter), "Quick match: matchmaking is not implemented yet"))
                .AddTo(_lifetime);

            _view.ChangeRulesClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HomePresenter), "Match rules are not implemented yet"))
                .AddTo(_lifetime);
        }
    }
}
