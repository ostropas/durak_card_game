using System;
using System.Linq;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Root;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Durak.Client.Tests.EditMode
{
    public sealed class SoundCatalogAssetTests
    {
        private const string CatalogPath = "Assets/_Project/Configs/Audio/SoundCatalog.asset";
        private const string BootstrapPath = "Assets/_Project/Scenes/Bootstrap.unity";

        private static SoundCatalog Catalog => AssetDatabase.LoadAssetAtPath<SoundCatalog>(CatalogPath);

        [Test]
        public void Catalog_HasOneEntryWithAddressableClipsForEverySound()
        {
            var catalog = Catalog;
            var addressables = AddressableAssetSettingsDefaultObject.Settings;

            foreach (var sound in Enum.GetValues(typeof(SoundId)).Cast<SoundId>().Where(sound => sound != SoundId.None))
            {
                var entries = catalog.Sounds.Where(entry => entry.Id == sound).ToArray();
                Assert.That(entries, Has.Length.EqualTo(1), sound.ToString());
                Assert.That(entries[0].Variants, Is.Not.Empty, sound.ToString());
                foreach (var variant in entries[0].Variants)
                {
                    var path = AssetDatabase.GUIDToAssetPath(variant.Clip.AssetGUID);
                    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(path), Is.Not.Null, sound.ToString());
                    Assert.That(addressables.FindAssetEntry(variant.Clip.AssetGUID), Is.Not.Null, path);
                }
            }

            Assert.That(catalog.Sounds.Where(entry => entry.Id == SoundId.None), Is.Empty);
        }

        [Test]
        public void EveryWidget_PlaysAUiSound()
        {
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/UI/Widgets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToArray();
            var feedbacks = prefabs
                .SelectMany(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<ButtonFeedback>(true))
                .ToArray();

            Assert.That(feedbacks, Is.Not.Empty);
            foreach (var feedback in feedbacks)
            {
                var sound = (SoundId)new SerializedObject(feedback).FindProperty("_sound").intValue;
                Assert.That(sound, Is.Not.EqualTo(SoundId.None), feedback.transform.root.name);
                Assert.That(GroupOf(sound), Is.EqualTo(SoundGroup.Ui), feedback.transform.root.name);
            }
        }

        [Test]
        public void PopupWindow_PlaysUiSounds()
        {
            var frame = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Windows/Window_Popup.prefab").GetComponent<WindowFrame>();

            Assert.That(frame.OpenSound, Is.Not.EqualTo(SoundId.None));
            Assert.That(frame.CloseSound, Is.Not.EqualTo(SoundId.None));
            Assert.That(GroupOf(frame.OpenSound), Is.EqualTo(SoundGroup.Ui));
            Assert.That(GroupOf(frame.CloseSound), Is.EqualTo(SoundGroup.Ui));
        }

        [Test]
        public void UiClips_PreloadTheirAudioData()
        {
            foreach (var variant in Catalog.Sounds.Where(entry => entry.Group == SoundGroup.Ui).SelectMany(entry => entry.Variants))
            {
                var path = AssetDatabase.GUIDToAssetPath(variant.Clip.AssetGUID);
                Assert.That(((AudioImporter)AssetImporter.GetAtPath(path)).GetOverrideSampleSettings("Android").preloadAudioData, Is.True, path);
            }
        }

        [Test]
        public void Bootstrap_GivesRootTheCatalog()
        {
            var wasLoaded = SceneManager.GetSceneByPath(BootstrapPath).isLoaded;
            var scene = EditorSceneManager.OpenScene(BootstrapPath, OpenSceneMode.Additive);
            try
            {
                var root = scene.GetRootGameObjects().Select(found => found.GetComponent<RootLifetimeScope>()).Single(found => found);
                var sounds = new SerializedObject(root).FindProperty("_sounds").objectReferenceValue;

                Assert.That(sounds, Is.SameAs(Catalog));
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static SoundGroup GroupOf(SoundId sound) => Catalog.Sounds.Single(entry => entry.Id == sound).Group;
    }
}
