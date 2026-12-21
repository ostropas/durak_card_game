using Durak.Client.Infrastructure.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Durak.Client.Editor.Text
{
    // TMP Settings is not in Resources, so the Editor answers TMP's lookup from the AssetDatabase.
    // In Play Mode TextMeshProAssetsStep takes over and restores this on exit.
    [InitializeOnLoad]
    internal static class EditorTextMeshProSettings
    {
        static EditorTextMeshProSettings() => ResourcesAPI.overrideAPI = new TextMeshProSettingsResources(FindSettings);

        private static TMP_Settings FindSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(TMP_Settings)))
            {
                return AssetDatabase.LoadAssetAtPath<TMP_Settings>(AssetDatabase.GUIDToAssetPath(guid));
            }

            return null;
        }
    }
}
