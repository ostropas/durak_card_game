using System;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Durak.Client.Infrastructure.Text
{
    // TMP finds its settings with Resources.Load("TMP Settings"). The settings live in the Boot group
    // instead, so that lookup is answered here; every other Resources call goes to Unity as usual.
    public sealed class TextMeshProSettingsResources : ResourcesAPI
    {
        public const string SettingsPath = "TMP Settings";

        private readonly Func<TMP_Settings> _settings;

        public TextMeshProSettingsResources(Func<TMP_Settings> settings) => _settings = settings;

        protected override Object Load(string path, Type systemTypeInstance)
        {
            if (systemTypeInstance == typeof(TMP_Settings) && path == SettingsPath)
            {
                return _settings();
            }

            return base.Load(path, systemTypeInstance);
        }
    }
}
