using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Root.Player;
using Durak.Client.UI.Looks;
using Durak.Contracts;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace Durak.Client.Root.Looks
{
    public sealed class FeltPresenter : IInitializable
    {
        private readonly FeltView _view;
        private readonly IProfileModel _profile;
        private readonly LookPictures _pictures;
        private readonly IAssetProvider _assets;
        private readonly ILogger _logger;
        private readonly IScopeLifetime _lifetime;

        public FeltPresenter(
            FeltView view,
            IProfileModel profile,
            LookPictures pictures,
            IAssetProvider assets,
            ILogger logger,
            IScopeLifetime lifetime)
        {
            _view = view;
            _profile = profile;
            _pictures = pictures;
            _assets = assets;
            _logger = logger;
            _lifetime = lifetime;
        }

        public void Initialize() =>
            _profile.Profile
                .Select(static profile => profile.Felt)
                .DistinctUntilChanged()
                .SubscribeAwait(async (felt, replaced) => await ShowAsync(felt, replaced), AwaitOperation.Switch)
                .AddTo(_lifetime);

        private async UniTask ShowAsync(LookId felt, CancellationToken replaced)
        {
            try
            {
                var texture = await _assets.LoadAsync<Texture2D>(_pictures.Get(felt).FeltAddress, replaced);
                replaced.ThrowIfCancellationRequested();
                _view.Show(texture);
            }
            catch (Exception exception) when (!replaced.IsCancellationRequested)
            {
                _logger.LogException(exception);
            }
        }
    }
}
