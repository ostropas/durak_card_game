using System;
using System.Collections.Generic;
using System.Linq;
using Durak.Client.Core.Lifetime;
using Durak.Client.Infrastructure.Assets;
using Durak.Client.Infrastructure.Audio;
using Durak.Client.Infrastructure.Haptics;
using Durak.Client.Infrastructure.Input;
using Durak.Client.Infrastructure.Localization;
using Durak.Client.Infrastructure.Network;
using Durak.Client.Infrastructure.Settings;
using Durak.Client.MainMenu;
using Durak.Client.MainMenu.Content;
using Durak.Client.MainMenu.Events;
using Durak.Client.MainMenu.Header;
using Durak.Client.MainMenu.Home;
using Durak.Client.MainMenu.Navigation;
using Durak.Client.MainMenu.Return;
using Durak.Client.MainMenu.Search;
using Durak.Client.MainMenu.Wallet;
using Durak.Client.Root.Navigation;
using Durak.Client.Root.Player;
using Durak.Client.Root.Tables;
using Durak.Client.UI.Search;
using Durak.Client.UI.Widgets;
using Durak.Client.UI.Windows;
using LitMotion;
using Durak.Contracts;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using MessageType = Durak.Contracts.MessageType;
using Object = UnityEngine.Object;

namespace Durak.Client.Tests.EditMode
{
    public sealed class MainMenuInstallerTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";

        private Scene _preview;
        private FakeConnectionStatus _connection;
        private FakeApiClient _api;
        private FakeRealtimeClient _client;
        private FakeAudio _audio;

        [SetUp]
        public void SetUp()
        {
            _preview = EditorSceneManager.NewPreviewScene();
            _connection = new FakeConnectionStatus(ConnectionStatus.Retrying);
            _api = new FakeApiClient();
            _client = new FakeRealtimeClient();
            _audio = new FakeAudio();
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(_preview);

        [Test]
        public void InstallMainMenu_InitializesAPresenterForEveryViewOfTheScene()
        {
            var errors = new List<Exception>();

            using var container = Install(CopyMainMenuCanvas(), errors.Add);

            Assert.That(errors, Is.Empty);
            var presenters = container.Resolve<IReadOnlyList<IInitializable>>();
            Assert.That(presenters, Has.Exactly(1).InstanceOf<HeaderPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<WalletPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<TabBarPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<ContentPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<HomePresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<EventsPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<SearchPresenter>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<OpponentSearch>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<WindowService>());
            Assert.That(presenters, Has.Exactly(1).InstanceOf<ReturnToMatchOpener>());
            Assert.That(container.Resolve<IWindowService>(), Is.SameAs(presenters.OfType<WindowService>().Single()));
        }

        [Test]
        public void PlayOnAnEvent_SoundsAndJoinsItsTable()
        {
            var canvas = CopyMainMenuCanvas();
            using var container = Install(canvas, static exception => throw exception);
            _connection.Value.Value = ConnectionStatus.Connected;
            var table = new CatalogTable(Id: 7, Entry: 200, Prize: 380, MinRating: null);
            _api.Answer(
                new[] { table },
                new CatalogEvent(Id: 9, EventTheme.Blitz, table, UsualPrize: null, TurnSeconds: 10, RemainingSeconds: 18000));

            var play = canvas.GetComponentInChildren<EventBlock>(true).GetComponentInChildren<UiButton>(true);
            play.GetComponent<ButtonFeedback>().OnPointerClick(null);
            play.GetComponent<Button>().onClick.Invoke();

            Assert.That(_audio.Played, Is.EqualTo(new[] { SoundId.Click }));
            Assert.That(_client.Sent, Is.EqualTo(new (MessageType, object)[] { (MessageType.QueueJoin, new QueueJoin(table.Id)) }));
        }

        [Test]
        public void MainMenuScope_AutoInjectsEveryButtonFeedbackOfTheScene()
        {
            WithMainMenuScene(scene =>
            {
                var scope = scene.GetRootGameObjects().Select(root => root.GetComponent<MainMenuLifetimeScope>()).Single(found => found);
                var injected = new SerializedObject(scope).FindProperty("autoInjectGameObjects");
                var roots = Enumerable.Range(0, injected.arraySize)
                    .Select(index => (GameObject)injected.GetArrayElementAtIndex(index).objectReferenceValue)
                    .Where(root => root)
                    .ToArray();
                var feedback = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ButtonFeedback>(true)).ToArray();

                Assert.That(feedback, Is.Not.Empty);
                foreach (var widget in feedback)
                {
                    Assert.That(
                        roots.Any(root => widget.transform.IsChildOf(root.transform)),
                        Is.True,
                        widget.name);
                }
            });
        }

        [Test]
        public void MainMenuScope_PlaysAPlaylistOfAddressableTracks()
        {
            WithMainMenuScene(scene =>
            {
                var scope = scene.GetRootGameObjects().Select(root => root.GetComponent<MainMenuLifetimeScope>()).Single(found => found);
                var playlist = (MusicPlaylist)new SerializedObject(scope).FindProperty("_music").objectReferenceValue;

                Assert.That(playlist, Is.Not.Null);
                Assert.That(playlist.Tracks, Is.Not.Empty);
                var addressables = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
                foreach (var track in playlist.Tracks)
                {
                    Assert.That(addressables.FindAssetEntry(track.AssetGUID), Is.Not.Null, track.AssetGUID);
                }
            });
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

        private IObjectResolver Install(GameObject canvas, Action<Exception> onError)
        {
            var builder = new ContainerBuilder();
            builder.RegisterEntryPointExceptionHandler(onError);
            builder.RegisterInstance<IProfileModel>(new FakeProfileModel(new PlayerProfile("Alice", AvatarId.Dancer, 900)));
            builder.RegisterInstance<IWalletModel>(new FakeWalletModel(250));
            builder.RegisterInstance<IConnectionStatusModel>(_connection);
            builder.RegisterInstance<IApiClient>(_api);
            builder.RegisterEntryPoint<TableCatalog>().AsSelf();
            builder.RegisterInstance<ISceneNavigation>(new FakeSceneNavigation());
            builder.RegisterInstance<IRealtimeClient>(_client);
            builder.RegisterInstance(new InterruptedMatch(_client, new ScopeLifetime()));
            builder.RegisterInstance<TimeProvider>(new FakeTimeProvider());
            builder.RegisterInstance<ILogger>(new Logger(new RecordingLogHandler()));
            builder.RegisterInstance<IScopeLifetime>(new ScopeLifetime());
            builder.RegisterInstance<ITexts>(new FakeTexts());
            builder.RegisterInstance<ISettingsModel>(new FakeSettings());
            builder.RegisterInstance<IBackButton>(new FakeBackButton());
            builder.RegisterInstance<IAssetProvider>(new FakeAssetProvider());
            builder.RegisterInstance<IAudioService>(_audio);
            builder.RegisterInstance<IHapticsService>(new FakeHaptics());
            builder.RegisterInstance(new ManualMotionDispatcher().Scheduler);
            builder.InstallMainMenu(
                canvas.GetComponentInChildren<HeaderView>(true),
                canvas.GetComponentInChildren<WalletView>(true),
                canvas.GetComponentInChildren<TabBar>(true),
                canvas.GetComponentInChildren<ContentView>(true),
                canvas.GetComponentInChildren<HomeView>(true),
                canvas.GetComponentInChildren<EventsView>(true),
                AssetDatabase.LoadAssetAtPath<EventLooks>("Assets/_Project/Configs/UI/EventLooks.asset"),
                canvas.GetComponentInChildren<SearchView>(true),
                (RectTransform)canvas.transform.Find("Windows"));
            return builder.Build();
        }

        // A copy in a preview scene, so painting it never dirties the scene the Editor has open.
        private GameObject CopyMainMenuCanvas()
        {
            GameObject canvas = null;
            WithMainMenuScene(scene =>
            {
                canvas = Object.Instantiate(scene.GetRootGameObjects().First(root => root.GetComponent<Canvas>()));
                SceneManager.MoveGameObjectToScene(canvas, _preview);
            });
            return canvas;
        }

        private static void WithMainMenuScene(Action<Scene> inspect)
        {
            var wasLoaded = SceneManager.GetSceneByPath(ScenePath).isLoaded;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                inspect(scene);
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
