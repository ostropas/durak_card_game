#if UNITY_EDITOR
using System.IO;
using Firebase;
using UnityEngine;
using ILogger = UnityEngine.ILogger;

namespace Durak.Client.Infrastructure.Firebase
{
    // The API key in google-services.json is meant for the signed Android app only, and the Editor cannot sign its requests.
    internal static class EditorFirebaseApp
    {
        private const string Tag = "Firebase";
        private const string KeyPath = "UserSettings/firebase-editor-key.txt";
        private const string ConfigFile = "google-services-desktop.json";

        public static void Create(ILogger logger)
        {
            if (!File.Exists(KeyPath))
            {
                logger.LogWarning(Tag, $"{KeyPath} is missing: the Editor falls back to the Android API key, which Firebase may reject");
                return;
            }

            var config = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ConfigFile));
            var options = AppOptions.LoadFromJsonConfig(config);
            options.ApiKey = File.ReadAllText(KeyPath).Trim();
            FirebaseApp.Create(options);
        }
    }
}
#endif
