using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Initialization;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Durak.Client.Infrastructure.Text
{
    // Must run before the first text is shown: TMP reads its settings synchronously.
    public sealed class TextMeshProAssetsStep : IInitializationStep, IDisposable
    {
        public const string SettingsAddress = "TMP Settings";
        public const string FontLabel = "tmp_font";

        private AsyncOperationHandle<TMP_Settings> _settings;
        private AsyncOperationHandle<IList<TMP_FontAsset>> _fonts;
        private ResourcesAPI _previousResources;
        private Func<int, string, TMP_FontAsset> _findFont;

        public async UniTask Run(CancellationToken cancellation)
        {
            _settings = Addressables.LoadAssetAsync<TMP_Settings>(SettingsAddress);
            _fonts = Addressables.LoadAssetsAsync<TMP_FontAsset>(FontLabel, null);
            await UniTask.WhenAll(
                _settings.ToUniTask(cancellationToken: cancellation),
                _fonts.ToUniTask(cancellationToken: cancellation));

            var settings = _settings.Result;
            _previousResources = ResourcesAPI.overrideAPI;
            ResourcesAPI.overrideAPI = new TextMeshProSettingsResources(() => settings);

            _findFont = new TextMeshProFontCatalog(_fonts.Result).Find;
            TMP_Text.OnFontAssetRequest += _findFont;
        }

        public void Dispose()
        {
            if (_findFont != null)
            {
                TMP_Text.OnFontAssetRequest -= _findFont;
                ResourcesAPI.overrideAPI = _previousResources;
                _findFont = null;
            }

            if (_fonts.IsValid())
            {
                Addressables.Release(_fonts);
            }

            if (_settings.IsValid())
            {
                Addressables.Release(_settings);
            }
        }
    }
}
