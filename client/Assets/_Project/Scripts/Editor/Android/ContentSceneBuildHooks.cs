using System;
using System.Reflection;
using UnityEditor;

namespace Durak.Client.Editor.Android
{
    // Crashlytics and the Android dependency resolver call AssetDatabase.Refresh from [PostProcessScene]. Scenes in a Content
    // Directory are processed by an import worker, where Refresh throws and fails the build. Both hooks do their work once per
    // process, so the worker is told it is done, and the main process still runs them for the Bootstrap scene.
    internal static class ContentSceneBuildHooks
    {
        [InitializeOnLoadMethod]
        private static void SkipInImportWorker()
        {
            if (!AssetDatabase.IsAssetImportWorkerProcess())
                return;

            SetStatic("Firebase.Crashlytics.Editor.AndroidPreBuild, Firebase.Crashlytics.Editor", "Generated", true);
            SetStatic("GooglePlayServices.PlayServicesResolver, Google.JarResolver", "scenesProcessed", 1);
        }

        private static void SetStatic(string typeName, string fieldName, object value)
        {
            var type = Type.GetType(typeName, throwOnError: true);
            var field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new MissingFieldException(type.FullName, fieldName);
            field.SetValue(null, value);
        }
    }
}
