using System;
using Durak.Client.UI.Theme;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Durak.Client.Editor.Theme
{
    // Prefab assets aren't loaded while the theme is edited, so they catch up when the theme asset is saved.
    [InitializeOnLoad]
    internal sealed class ThemePrefabUpdater : AssetPostprocessor
    {
        private const string SearchRoot = "Assets/_Project";

        static ThemePrefabUpdater() => PrefabStage.prefabStageClosing += OnPrefabStageClosing;

        // The open prefab is skipped while the theme is saved; if it closes without being saved, it catches up here.
        private static void OnPrefabStageClosing(PrefabStage stage)
        {
            var prefabPath = stage.assetPath;
            EditorApplication.delayCall += () => UpdatePrefabFromItsThemes(prefabPath);
        }

        private static void UpdatePrefabFromItsThemes(string prefabPath)
        {
            if (!prefabPath.StartsWith(SearchRoot + "/", StringComparison.Ordinal))
            {
                return;
            }

            foreach (var dependency in AssetDatabase.GetDependencies(prefabPath, true))
            {
                if (AssetDatabase.GetMainAssetTypeAtPath(dependency) != typeof(UiTheme))
                {
                    continue;
                }

                // An unsaved theme is left to its own save, so a prefab never runs ahead of the theme file.
                var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(dependency);
                if (theme && !EditorUtility.IsDirty(theme))
                {
                    UpdatePrefab(prefabPath, theme);
                }
            }
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
            {
                if (AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(UiTheme))
                {
                    continue;
                }

                // Deferred: saving prefabs from inside an import callback would nest imports.
                var themePath = path;
                EditorApplication.delayCall += () => UpdatePrefabs(themePath);
            }
        }

        private static void UpdatePrefabs(string themePath)
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(themePath);
            if (!theme)
            {
                return;
            }

            // The prefab open in Prefab Mode may hold unsaved edits; the live reapply already covers it.
            var openStage = PrefabStageUtility.GetCurrentPrefabStage();
            var openPrefabPath = openStage ? openStage.assetPath : null;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { SearchRoot }))
            {
                var prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                if (prefabPath == openPrefabPath
                    || Array.IndexOf(AssetDatabase.GetDependencies(prefabPath, true), themePath) < 0)
                {
                    continue;
                }

                UpdatePrefab(prefabPath, theme);
            }
        }

        private static void UpdatePrefab(string prefabPath, UiTheme theme)
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath))
            {
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var changed = false;
                foreach (var themed in root.GetComponentsInChildren<ThemeGraphic>(true))
                {
                    if (!themed.Uses(theme) || !themed.OwnsColor())
                    {
                        continue;
                    }

                    var graphic = themed.GetComponent<Graphic>();
                    var color = themed.ResolveEditorColor();
                    if (graphic.color == color)
                    {
                        continue;
                    }

                    graphic.color = color;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(graphic);
                    changed = true;
                }

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
