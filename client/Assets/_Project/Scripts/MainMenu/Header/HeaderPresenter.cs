using Durak.Client.Core.Lifetime;
using System;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Root.Player;
using Durak.Client.UI.Settings;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.MainMenu.Header
{
    public sealed class HeaderPresenter : IInitializable
    {
        private readonly IHeaderView _view;
        private readonly IProfileModel _profile;
        private readonly IWindowService _windows;
        private readonly ITexts _texts;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public HeaderPresenter(
            IHeaderView view,
            IProfileModel profile,
            IWindowService windows,
            ITexts texts,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _view = view;
            _profile = profile;
            _windows = windows;
            _texts = texts;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize()
        {
            _profile.Profile
                .CombineLatest(_texts.Language, static (profile, _) => profile)
                .Subscribe(this, static (profile, presenter) => presenter.Show(profile))
                .AddTo(_lifetime);

            _view.ChatClicked
                .Subscribe(_logger, static (_, logger) => logger.Log(nameof(HeaderPresenter), "Chat is not implemented yet"))
                .AddTo(_lifetime);

            _view.SettingsClicked
                .Subscribe(this, static (_, presenter) => presenter.OpenSettingsAsync().Forget())
                .AddTo(_lifetime);
        }

        private async UniTaskVoid OpenSettingsAsync()
        {
            try
            {
                await _windows.OpenAsync<SettingsPresenter>(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logger.LogException(exception);
            }
        }

        private void Show(PlayerProfile profile)
        {
            _view.Player.SetName(profile.Name);
            _view.Player.SetLevel(_texts.Get(TextId.PlayerLevel, profile.Level), profile.LevelProgress);
        }
    }
}
