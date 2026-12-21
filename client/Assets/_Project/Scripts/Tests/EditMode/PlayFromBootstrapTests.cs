using Durak.Client.Editor.SceneFlow;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Durak.Client.Tests.EditMode
{
    public sealed class PlayFromBootstrapTests
    {
        [Test]
        public void PlayMode_StartsFromTheFirstSceneInBuildSettings()
        {
            var previous = EditorSceneManager.playModeStartScene;
            try
            {
                EditorSceneManager.playModeStartScene = null;

                PlayFromBootstrap.Apply();

                Assert.That(EditorBuildSettings.scenes, Is.Not.Empty);
                Assert.That(AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene), Is.EqualTo(EditorBuildSettings.scenes[0].path));
            }
            finally
            {
                EditorSceneManager.playModeStartScene = previous;
            }
        }
    }
}
