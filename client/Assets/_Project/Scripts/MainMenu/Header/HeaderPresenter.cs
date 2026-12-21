using Durak.Client.Core.Lifetime;
using Durak.Client.Root.Player;
using Durak.Client.UI.Widgets;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Header
{
    public sealed class HeaderPresenter : IInitializable
    {
        private readonly IHeaderView _view;
        private readonly IProfileModel _profile;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public HeaderPresenter(IHeaderView view, IProfileModel profile, ILogger logger, IScopeLifetime lifetime)
        {
            _view = view;
            _profile = profile;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _profile.Profile
                .Subscribe(_view.Player, static (profile, player) => Show(profile, player))
                .AddTo(_lifetime);

            _view.ChatClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HeaderPresenter), "Chat is not implemented yet"))
                .AddTo(_lifetime);

            _view.SettingsClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HeaderPresenter), "Settings are not implemented yet"))
                .AddTo(_lifetime);
        }

        private static void Show(PlayerProfile profile, IPlayerHeaderView player)
        {
            player.SetName(profile.Name);
            player.SetLevel(profile.Level, profile.LevelProgress);
        }
    }
}
