using UnityEditor;
using UnityEditor.SceneManagement;

namespace Durak.Client.Editor.SceneFlow
{
    // Child scenes are built only under Root, so Play always starts from Bootstrap, whatever scene is open.
    [InitializeOnLoad]
    public static class PlayFromBootstrap
    {
        public const string ScenePath = "Assets/_Project/Scenes/Bootstrap.unity";

        static PlayFromBootstrap() => EditorApplication.delayCall += Apply;

        public static void Apply() =>
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
    }
}
