using System.Linq;
using Durak.Client.Infrastructure.Loading;
using Durak.Client.Infrastructure.Text;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class TextMeshProResourcesTests
    {
        private const string TempFolder = "Assets/TextMeshProResourcesTests";

        private ResourcesAPI _previousResources;
        private TMP_Settings _settings;

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(TempFolder);
            _previousResources = ResourcesAPI.overrideAPI;
            _settings = ScriptableObject.CreateInstance<TMP_Settings>();
        }

        [TearDown]
        public void TearDown()
        {
            ResourcesAPI.overrideAPI = _previousResources;
            Object.DestroyImmediate(_settings);
            AssetDatabase.DeleteAsset(TempFolder);
        }

        [Test]
        public void SettingsResources_AnswersTheTmpSettingsLookup()
        {
            ResourcesAPI.overrideAPI = new TextMeshProSettingsResources(() => _settings);

            Assert.That(Resources.Load<TMP_Settings>(TextMeshProSettingsResources.SettingsPath), Is.SameAs(_settings));
        }

        [Test]
        public void SettingsResources_LeavesOtherTypesAtTheSettingsPathToUnity()
        {
            var probe = CreateResource<TMP_StyleSheet>(TextMeshProSettingsResources.SettingsPath);
            ResourcesAPI.overrideAPI = new TextMeshProSettingsResources(() => _settings);

            Assert.That(Resources.Load<TMP_StyleSheet>(TextMeshProSettingsResources.SettingsPath), Is.SameAs(probe));
        }

        [Test]
        public void SettingsResources_LeavesSettingsAtOtherPathsToUnity()
        {
            var probe = CreateResource<TMP_Settings>("Probe Settings");
            ResourcesAPI.overrideAPI = new TextMeshProSettingsResources(() => _settings);

            Assert.That(Resources.Load<TMP_Settings>("Probe Settings"), Is.SameAs(probe));
        }

        [Test]
        public void FontCatalog_FindsAFontByNameIgnoringCase()
        {
            var font = ScriptableObject.CreateInstance<TMP_FontAsset>();
            font.name = "Display SDF";
            try
            {
                var catalog = new TextMeshProFontCatalog(new[] { font });

                Assert.That(catalog.Find(0, "display sdf"), Is.SameAs(font));
                Assert.That(catalog.Find(0, "Body SDF"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(font);
            }
        }

        [Test]
        public void TmpAssets_AreOutsideResources()
        {
            Assert.That(AssetDatabase.FindAssets("t:" + nameof(TMP_Settings)), Is.Not.Empty);

            foreach (var type in new[] { nameof(TMP_Settings), nameof(TMP_FontAsset), nameof(TMP_SpriteAsset), nameof(TMP_StyleSheet) })
            {
                foreach (var guid in AssetDatabase.FindAssets("t:" + type))
                {
                    Assert.That(AssetDatabase.GUIDToAssetPath(guid), Does.Not.Contain("/Resources/"));
                }
            }
        }

        [Test]
        public void BuildScenes_DoNotDependOnTextMeshPro()
        {
            Assert.That(EditorBuildSettings.scenes, Is.Not.Empty);

            foreach (var scene in EditorBuildSettings.scenes)
            {
                foreach (var path in AssetDatabase.GetDependencies(scene.path, recursive: true))
                {
                    var type = AssetDatabase.GetMainAssetTypeAtPath(path);
                    if (type == typeof(MonoScript))
                    {
                        type = AssetDatabase.LoadAssetAtPath<MonoScript>(path).GetClass();
                    }

                    var isTextMeshPro = type != null && (type.Namespace == nameof(TMPro) || typeof(TMP_Text).IsAssignableFrom(type));
                    Assert.That(isTextMeshPro, Is.False,
                        scene.path + " shows before TextMeshProAssetsStep has run, yet depends on " + path);
                }
            }
        }

        [Test]
        public void EveryGameFont_ShipsInTheTmpSettingsGroupWithTheFontLabel()
        {
            var addressables = AddressableAssetSettingsDefaultObject.Settings;
            var settingsGuid = AssetDatabase.FindAssets("t:" + nameof(TMP_Settings))[0];
            var settingsEntry = addressables.FindAssetEntry(settingsGuid);
            Assert.That(settingsEntry, Is.Not.Null, "TMP Settings is not addressable");
            Assert.That(settingsEntry.address, Is.EqualTo(TextMeshProAssetsStep.SettingsAddress));

            var fonts = AssetDatabase.FindAssets("t:" + nameof(TMP_FontAsset), new[] { "Assets/_Project" });
            Assert.That(fonts, Is.Not.Empty);
            foreach (var guid in fonts)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var entry = addressables.FindAssetEntry(guid);
                Assert.That(entry, Is.Not.Null, path);
                Assert.That(entry.parentGroup, Is.SameAs(settingsEntry.parentGroup), path);
                Assert.That(entry.labels, Does.Contain(TextMeshProAssetsStep.FontLabel), path);
            }
        }

        [Test]
        public void MessageOfTheLoadingScreen_ShipsUnderItsAddressAsAText()
        {
            var entry = AddressableAssetSettingsDefaultObject.Settings.groups
                .SelectMany(group => group.entries)
                .Single(candidate => candidate.address == LoadingScreen.MessageAddress);

            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(entry.AssetPath).GetComponent<TMP_Text>(), Is.Not.Null);
        }

        private static T CreateResource<T>(string name) where T : ScriptableObject
        {
            if (!AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.CreateFolder("Assets", "TextMeshProResourcesTests");
                AssetDatabase.CreateFolder(TempFolder, "Resources");
            }

            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, TempFolder + "/Resources/" + name + ".asset");
            return asset;
        }
    }
}
