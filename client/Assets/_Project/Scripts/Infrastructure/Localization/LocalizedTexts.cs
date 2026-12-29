using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Durak.Client.Infrastructure.Initialization;
using R3;
using Unity.Localization;
using UnityEngine;

namespace Durak.Client.Infrastructure.Localization
{
    // Must run before the first scene opens: presenters read their texts synchronously.
    public sealed class LocalizedTexts : IInitializationStep, ITexts, ILanguageService, IDisposable
    {
        public const string Table = "Texts";

        private const string LanguageKey = "settings.language";

        private static readonly string[] Keys = Enum.GetNames(typeof(TextId));

        private readonly ReactiveProperty<string> _language = new("");

        public ReadOnlyReactiveProperty<string> Language => _language;

        public async UniTask Run(CancellationToken cancellation)
        {
            await LocalizationSettings.InitializeAsync().AsUniTask().AttachExternalCancellation(cancellation);
            if (LocalizationSettings.Instance.GetLocale(PlayerPrefs.GetString(LanguageKey)) is { } picked)
            {
                LocalizationSettings.SelectedLocale = picked;
            }

            LocalizationSettings.SelectedLocaleChanged += Follow;
            Follow(LocalizationSettings.SelectedLocale);
        }

        public string Get(TextId id, params object[] arguments) =>
            LocalizationSettings.ResourceDatabase.GetLocalizedString(Table, Keys[(int)id], null, arguments);

        public void SelectNext()
        {
            var locales = LocalizationSettings.Instance.AvailableLocales.ToList();
            var next = locales.IndexOf(LocalizationSettings.SelectedLocale) + 1;
            var picked = locales[next % locales.Count];
            LocalizationSettings.SelectedLocale = picked;
            PlayerPrefs.SetString(LanguageKey, picked.Code);
            PlayerPrefs.Save();
        }

        public void Dispose()
        {
            LocalizationSettings.SelectedLocaleChanged -= Follow;
            _language.Dispose();
        }

        private void Follow(Locale locale) => _language.Value = locale.LocaleName;
    }
}
