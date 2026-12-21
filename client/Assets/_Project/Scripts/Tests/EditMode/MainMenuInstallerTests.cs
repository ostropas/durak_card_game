using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.MainMenu;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.Root.Player;
using Durak.Client.UI.Widgets;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MainMenuInstallerTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";

        private Scene _preview;

        [SetUp]
        public void SetUp() => _preview = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(_preview);

        [Test]
        public void InstallMainMenu_InitializesAPresenterForEveryViewOfTheScene()
        {
            var canvas = CopyMainMenuCanvas();
            var errors = new List<Exception>();
            var builder = new ContainerBuilder();
            builder.RegisterEntryPointExceptionHandler(errors.Add);
            builder.RegisterInstance<IProfileModel>(new FakeProfileModel(new PlayerProfile("Alice", 3, 0.5f, 900)));
            builder.RegisterInstance<IWalletModel>(new FakeWalletModel(250));
            builder.RegisterInstance<ILogger>(new Logger(new RecordingLogHandler()));
            builder.RegisterInstance<IScopeLifetime>(new ScopeLifetime());
            builder.InstallMainMenu(
                canvas.GetComponentInChildren<HeaderView>(true),
                canvas.GetComponentInChildren<WalletView>(true),
                canvas.GetComponentInChildren<TabBar>(true),
                canvas.GetComponentInChildren<ContentView>(true),
                canvas.GetComponentInChildren<HomeView>(true));

            using var container = builder.Build();

            Assert.That(errors, Is.Empty);
            var presenters = container.Resolve<IReadOnlyList<IInitializable>>();
            Assert.That(presenters, Has.Exactly(1).InstanceOf<HeaderPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<WalletPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<TabBarPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<ContentPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<HomePresenter>());
        }

        [Test]
        public void TabBarPrefab_ReportsEveryMainMenuTabAtItsIndex()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/Widgets/TabBar.prefab");
            var tabBar = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(tabBar, _preview);
            var tabs = (MainMenuTab[])Enum.GetValues(typeof(MainMenuTab));
            var reported = new List<int>();
            using var subscription = tabBar.GetComponent<TabBar>().TabClicked.Subscribe(reported.Add);

            Assert.That(tabBar.GetComponentsInChildren<TabButton>(true).Length, Is.EqualTo(tabs.Length));
            foreach (var tab in tabs)
            {
                tabBar.transform.Find("Tab_" + tab).GetComponent<Button>().onClick.Invoke();
                Assert.That(reported[^1], Is.EqualTo((int)tab), tab.ToString());
            }
        }

        // A copy in a preview scene, so painting it never dirties the scene the Editor has open.
        private GameObject CopyMainMenuCanvas()
        {
            var wasLoaded = SceneManager.GetSceneByPath(ScenePath).isLoaded;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var canvas = Object.Instantiate(scene.GetRootGameObjects().First(root => root.GetComponent<Canvas>()));
                SceneManager.MoveGameObjectToScene(canvas, _preview);
                return canvas;
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
