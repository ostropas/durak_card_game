using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Network;
using Durak.Client.MainMenu.Cheats;
using Durak.Client.Root.Player;
using Durak.Client.UI.Windows;
using Durak.Contracts;
using R3;
using UnityEngine;

namespace Durak.Client.MainMenu.Profile
{
    public sealed class ProfilePresenter : IWindowPresenter
    {
        public const string Address = "Window_Profile";

        private const string Tag = "Profile";

        private readonly IProfileView _view;
        private readonly IProfileModel _profile;
        private readonly IApiClient _api;
        private readonly IConnectionStatusModel _connection;
        private readonly IWindowService _windows;
        private readonly ILogger _logger;

        public ProfilePresenter(
            IProfileView view,
            IProfileModel profile,
            IApiClient api,
            IConnectionStatusModel connection,
            IWindowService windows,
            ILogger logger)
        {
            _view = view;
            _profile = profile;
            _api = api;
            _connection = connection;
            _windows = windows;
            _logger = logger;
        }

        public void Open(CompositeDisposable untilClosed)
        {
            var typedNameOrNull = new ReactiveProperty<string>().AddTo(untilClosed);
            var clickedAvatarOrNull = new ReactiveProperty<AvatarId?>().AddTo(untilClosed);
            var isSaving = new ReactiveProperty<bool>().AddTo(untilClosed);
            var chosen = _profile.Profile
                .CombineLatest(
                    typedNameOrNull,
                    clickedAvatarOrNull,
                    static (current, name, avatar) => new PublicProfile(name ?? current.Name, avatar ?? current.Avatar))
                .ToReadOnlyReactiveProperty()
                .AddTo(untilClosed);
            _view.SetFailed(false);
            _view.SetCheatsShown(Debug.isDebugBuild);

            _view.NameChanged
                .Subscribe(typedNameOrNull, static (name, typed) => typed.Value = name.Trim())
                .AddTo(untilClosed);

            _view.AvatarClicked
                .Subscribe(clickedAvatarOrNull, static (avatar, clicked) => clicked.Value = avatar)
                .AddTo(untilClosed);

            _profile.Profile
                .Where(typedNameOrNull, static (_, typed) => typed.Value == null)
                .Subscribe(_view, static (current, view) => view.SetName(current.Name))
                .AddTo(untilClosed);

            chosen
                .Subscribe(_view, static (profile, view) => view.SelectAvatar(profile.Avatar))
                .AddTo(untilClosed);

            // The saved profile comes back over the connection.
            chosen
                .CombineLatest(
                    _connection.Status,
                    isSaving,
                    static (profile, status, saving) => !saving && status == ConnectionStatus.Connected && NicknameRules.IsValid(profile.Nickname))
                .Subscribe(_view, static (enabled, view) => view.SetSaveEnabled(enabled))
                .AddTo(untilClosed);

            _view.SaveClicked
                .SubscribeAwait(async (_, closed) => await SaveAsync(chosen.CurrentValue, isSaving, closed), AwaitOperation.Drop)
                .AddTo(untilClosed);

            _view.CheatsClicked
                .SubscribeAwait(async (_, closed) => await OpenCheatsAsync(closed), AwaitOperation.Drop)
                .AddTo(untilClosed);
        }

        private async UniTask OpenCheatsAsync(CancellationToken closed)
        {
            try
            {
                await _windows.OpenAsync<CheatsPresenter>(closed);
            }
            catch (Exception exception) when (!closed.IsCancellationRequested)
            {
                _logger.LogException(exception);
            }
        }

        private async UniTask SaveAsync(PublicProfile chosen, ReactiveProperty<bool> isSaving, CancellationToken closed)
        {
            isSaving.Value = true;
            _view.SetFailed(false);
            try
            {
                await _api.PutProfileAsync(chosen, closed);
                _windows.Close<ProfilePresenter>();
            }
            catch (Exception exception) when (!closed.IsCancellationRequested)
            {
                _logger.LogWarning(Tag, $"The profile is not saved: {exception.Message}");
                _view.SetFailed(true);
                isSaving.Value = false;
            }
        }
    }
}
