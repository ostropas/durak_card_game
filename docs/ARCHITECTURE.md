# Durak Online — Architecture

> A multiplayer Durak card game for Android (APK): a thin Unity client, a server-authoritative .NET backend, Google Cloud and Firebase infrastructure.
> The project shows a production approach to a client-server mobile game: server-side game logic, a realtime protocol,
> player progress sync, live ops (tournaments, chat, events), tests and CI/CD.

**Status.** This document is the target design: it describes how the finished project works, not only what exists today.

- **Client, built:** the Bootstrap scene with the Root and MainMenu scopes, scene flow, initialization steps, the loading screen, `IScopeLifetime`, Addressables with Content Directory groups, the uGUI layer of §4.9 (widgets, windows, settings, audio, theme), the main menu shell with a local guest profile, and EditMode tests for all of it, run by `.github/workflows/client.yml`.
- **Server, built:** the solution skeleton and its CI (`.github/workflows/server.yml`: build, test and a coverage summary). `Durak.Server` answers `/health`. `Durak.Domain` holds the rules engine for the throw-in mode and the seeded random source, `Durak.Bots` holds `EasyBot`, both with tests. `tools/Durak.BotRunner` plays two bots against each other in the console. The other projects are empty.
- **Contracts, built:** `ProtocolVersion`.
- **Not started:** the transfer mode, `HardBot`, protocol messages, client networking, the Gameplay scope, Firebase, persistence and cloud infrastructure.
- **ADRs, written:** 0001, 0002 and 0005 in `docs/adr/`.

The §3 tree marks paths that don't exist yet as *(planned)*, and the scope table in §4.2 lists planned registrations separately.

---

## 0. TL;DR

| Layer | Technology |
|---|---|
| Client | Unity 6 (6000.7), C#, **VContainer**, **Addressables**, **UniTask**, **R3**, **MVP**, uGUI, LitMotion, Input System, Firebase SDK (Auth, Crashlytics, Analytics, Remote Config, FCM) |
| Contracts | `Durak.Contracts` — netstandard2.1, shared by client and server (UPM package), MessagePack |
| Server | .NET 10, ASP.NET Core (REST + WebSocket), **Microsoft Orleans** (matches, players, tournaments and chat rooms as actors), EF Core + PostgreSQL, Redis, OpenTelemetry |
| Cloud | **Google Cloud**: GKE Autopilot (game server), Cloud Run (LiveOps console), Cloud SQL for PostgreSQL, Memorystore for Redis, Cloud Storage, Pub/Sub, BigQuery, Secret Manager, Cloud Logging / Trace / Monitoring; infrastructure as code with Terraform |
| Firebase | The same GCP project: Auth, Crashlytics, Analytics (+ BigQuery export), Remote Config, Cloud Messaging |
| CI/CD | GitHub Actions + Workload Identity Federation: `dotnet test` → image in Artifact Registry → Helm deploy to GKE; GameCI → Unity tests → APK in GitHub Releases |

Key principles:

1. **The server is authoritative.** The client sends only *intents* ("beat 7♥ with Q♥"); the server validates them, changes the state and broadcasts events.
2. **Thin client.** The client has no game rules. Along with the state, the server sends the list of available actions; the client only displays and animates.
3. **Hidden information stays on the server.** Each player receives only their own cards; opponents appear as card counts. There is nothing to cheat with.
4. **One realtime channel.** One WebSocket connection per client carries gameplay, chat, notifications and presence. REST covers everything that isn't realtime (profile, progress, shop, tournament list).
5. **Firebase and GCP are one project.** Authentication, push, analytics and server infrastructure live in a single Google Cloud project with shared IAM and no service-account keys in code.

Principles 1–3 are recorded in [ADR 0001](adr/0001-server-authoritative.md).

---

## 1. Goals and What the Project Demonstrates

Durak is a skill game: the outcome depends on decisions, which makes it a good fit for rating, matchmaking and tournaments.

| Area | How the project shows it |
|---|---|
| Unity / C#, mobile | Android client on Unity 6; tuned for low-end devices, safe area, varied aspect ratios |
| Software architecture, design patterns | MVP, modular asmdefs that mirror DI scopes, app state machine, event-driven protocol; decisions recorded as ADRs in `docs/adr/` |
| Dependency injection | VContainer with Root / MainMenu / Gameplay scopes; presenters are plain C# classes with constructor injection |
| Testing, CI | xUnit and FsCheck on the server, Unity Test Framework on the client, GitHub Actions; CI and coverage badges in the README |
| **Server-side game logic** | The whole rules engine runs on the server, one Orleans grain per match |
| **GCP** | GKE Autopilot, Cloud SQL, Memorystore, Cloud Storage, Pub/Sub, BigQuery, Terraform, Workload Identity |
| **Firebase** | Auth (the server verifies ID tokens), Crashlytics, Analytics → BigQuery, Remote Config, FCM via the Firebase Admin SDK |
| Live ops, release management | Tournaments, scheduled events, Remote Config, feature flags, protocol-version force update, semantic versions and a changelog, a LiveOps console |
| Game AI | Server-side Durak bots (lobby fill, replacing a player who left): heuristic → Monte Carlo (ISMCTS) |
| UI/UX, animation, audio, tools | Card animations, haptics, sound; a match replay viewer and a debug console |
| AI-assisted development | A README section on how AI tools were used, how their output was reviewed, and which tests guard it (see `AGENTS.md` and the code-review agent) |

### 1.1 Why GCP

- Firebase is a GCP project. The server calls the Firebase Admin SDK (token verification, push) through Workload Identity, with no JSON keys.
- Analytics lands in one place, BigQuery: Firebase Analytics exports there natively, and server events arrive through Pub/Sub.
- One IAM model covers the game server, the database, storage and Firebase.

### 1.2 Stack Decisions

- **R3 instead of UniRx.** UniRx is archived; R3 is its successor by the same author (Cysharp). `TimeProvider` and `FrameProvider` make timers and animations testable, the Observable Tracker catches leaked subscriptions, and it allocates less. Differences are listed in §4.4.
- **WebSocket, not SignalR.** Gameplay runs over a plain WebSocket with its own protocol (sequence numbers, acks, resync). The SignalR client is fragile in Unity under IL2CPP, and a custom protocol shows more.
- **PostgreSQL, not Firestore, for player data.** Firestore looks natural next to Firebase, but the economy is server-side: grants must happen in transactions with unique keys (idempotent rewards), and the client never writes to the database. This decision gets its own ADR (`0004-postgres-vs-firestore.md`).
- **Monorepo.** Client, server and shared contracts live in one repository, so a protocol change lands in one commit on both sides (layout in §3).

---

## 2. Overall Architecture

```mermaid
flowchart LR
    subgraph Android["Android client (Unity)"]
        UI[Views / uGUI] --> P[Presenters]
        P --> M[Models / ReactiveProperty]
        P --> S[Services]
        S --> RT[RealtimeClient<br/>WebSocket]
        S --> API[ApiClient<br/>REST]
        S --> FB[Firebase SDK]
        S --> AD[Addressables]
    end

    subgraph GCP["Google Cloud project (= Firebase project)"]
        LB["External Application LB<br/>(Gateway API, TLS, WS timeout 1h)"]
        subgraph GKE["GKE Autopilot"]
            GW["Durak.Server pods<br/>ASP.NET Core: REST + /ws<br/>+ Orleans silo"]
        end
        CR["Cloud Run<br/>LiveOps Console (Blazor)<br/>behind IAP"]
        SQL[(Cloud SQL<br/>PostgreSQL)]
        RD[(Memorystore<br/>Redis)]
        GCS[(Cloud Storage<br/>match replays)]
        PS[[Pub/Sub]]
        BQ[(BigQuery)]
        SM[Secret Manager]
        OBS[Cloud Logging / Trace / Monitoring]
        subgraph Firebase
            FA[Auth]
            FC[Crashlytics / Analytics]
            RC[Remote Config]
            FCM[Cloud Messaging]
        end
    end

    RT -- "wss:// (MessagePack)" --> LB
    API -- "https:// (JSON)" --> LB
    LB --> GW
    FB --> FA & FC & RC
    GW -- "verify ID token" --> FA
    GW -- "push (Admin SDK)" --> FCM
    GW --> SQL & RD & GCS & SM
    GW -- "game events" --> PS -- "BigQuery subscription" --> BQ
    FC -- "Analytics export" --> BQ
    GW -. OpenTelemetry .-> OBS
    CR --> GW
```

### Why Orleans

A Durak match is a **stateful** object: deck, hands, table, timers. The match must live in exactly one place, its commands must run one at a time, and with several server pods the players of one match may be connected to different pods.

Orleans handles all of this out of the box:

- `MatchGrain` — one actor per match, single-threaded (no locks), timers via `RegisterGrainTimer`.
- `PlayerGrain` — the player's session, their WebSocket subscription, their current match.
- `MatchmakerGrain`, `TournamentGrain`, `ChatRoomGrain`, `LeaderboardGrain`.
- Any pod accepts a WebSocket connection; grain events reach the pod holding the player's socket through a grain observer (`IPlayerConnectionObserver`).
- Locally it's one silo in one process; in GKE it's N pods. **The code doesn't change**, so the MVP never needs a rewrite.

A simpler alternative: a single server instance with in-memory matches behind `IMatchRegistry` and Redis pub/sub as a backplane. Orleans is the stronger showcase. The decision and its alternatives are recorded in [ADR 0002](adr/0002-orleans.md).

---

## 3. Repository Layout

```
durak/
├─ client/                          # Unity project
│  ├─ Assets/
│  │  ├─ _Project/
│  │  │  ├─ Scripts/                # one asmdef per folder
│  │  │  │  ├─ Core/                # IScopeLifetime, MVP base types, cross-scope types (MatchEntry), utilities
│  │  │  │  ├─ Infrastructure/      # Network (WS/REST), Firebase, Addressables, SceneFlow, Settings, Audio, Haptics, Input, Lifecycle, Performance
│  │  │  │  ├─ UI/                  # Shared uGUI: widgets, windows, SafeAreaFitter, UiTheme
│  │  │  │  ├─ Root/                # RootLifetimeScope, InitializationLogic, player data
│  │  │  │  ├─ MainMenu/            # MainMenuLifetimeScope: lobby, matchmaking, tournaments, chat, profile, shop
│  │  │  │  ├─ Gameplay/            # GameplayLifetimeScope: table, hand, animations, quick phrases
│  │  │  │  ├─ Editor/              # Editor-only tools: the UI art generator (Durak/UI/Generate Art), the VIBRATE manifest callback
│  │  │  │  └─ Tests/EditMode/      # EditMode tests (PlayMode planned)
│  │  │  ├─ Addressables/           # (planned) Content directories shipped in the APK: card skins, tables, event themes
│  │  │  ├─ Art/UI/                 # Generated sprites, felt textures and icon PNGs, the UI_Common sprite atlas, fonts
│  │  │  ├─ Configs/                # SceneCatalog (Addressable references to child scenes), UI/UiTheme
│  │  │  ├─ Prefabs/                # LoadingScreen overlay; UI/Widgets: shared widget prefabs; UI/Windows: Window_Popup and its variants
│  │  │  └─ Scenes/                 # Bootstrap (the only scene in Build Settings), MainMenu (Addressable); Gameplay planned
│  ├─ Packages/manifest.json        # "com.durak.contracts": "file:../../shared/Durak.Contracts"
│  └─ .gitignore                    # Unity ignore rules, anchored to client/
├─ shared/
│  └─ Durak.Contracts/              # UPM package: package.json + Runtime/ (asmdef + sources, C# 9)
│     └─ Runtime/                   # ProtocolVersion, IsExternalInit polyfill
│        ├─ Messages/               # (planned) C2S / S2C messages
│        └─ Dto/                    # (planned) REST DTOs
├─ server/
│  ├─ Durak.slnx
│  ├─ Directory.Build.props         # net10.0, nullable, warnings as errors
│  ├─ Directory.Packages.props      # central package versions
│  ├─ src/
│  │  ├─ Durak.Contracts/           # csproj only: compiles shared/Durak.Contracts/Runtime/**/*.cs for netstandard2.1
│  │  ├─ Durak.Server/              # ASP.NET Core host: REST, /ws, Orleans silo
│  │  ├─ Durak.Domain/              # Rules engine: pure C#, no I/O
│  │  ├─ Durak.Bots/                # AI opponents
│  │  ├─ Durak.Grains.Abstractions/ # Grain interfaces
│  │  ├─ Durak.Grains/              # Match, Player, Matchmaker, Tournament, Chat
│  │  ├─ Durak.Persistence/         # EF Core, migrations, repositories
│  │  ├─ Durak.Analytics/           # (planned) Publishing game events to Pub/Sub
│  │  └─ Durak.LiveOps.Admin/       # (planned) Blazor console (stretch goal)
│  └─ tests/
│     ├─ Durak.Domain.Tests/        # xUnit, property-based (FsCheck)
│     ├─ Durak.Bots.Tests/          # xUnit, FsCheck: bots play whole games
│     ├─ Durak.Grains.Tests/        # (planned) Orleans TestCluster
│     └─ Durak.Server.IntegrationTests/  # (planned) WebApplicationFactory + Testcontainers
├─ tools/
│  ├─ Durak.BotRunner/              # Console: bots play a game, replayed from its seed
│  └─ Durak.LoadTest/               # (planned) NBomber: N bot clients over WebSocket
├─ infra/
│  └─ terraform/                    # (planned) GCP project, GKE, Cloud SQL, Memorystore, GCS, IAM, Pub/Sub, BigQuery
├─ deploy/
│  └─ helm/durak-server/            # (planned) Deployment, Service, Gateway/HTTPRoute, GCPBackendPolicy, HPA, PDB
├─ docs/
│  ├─ ARCHITECTURE.md
│  ├─ PROTOCOL.md                   # (planned)
│  └─ adr/                          # 0001-server-authoritative.md, 0002-orleans.md, 0005-match-command-log.md; (planned) 0003-gke-vs-cloud-run.md, 0004-postgres-vs-firestore.md, ...
├─ AGENTS.md                        # Rules for AI agents and the code-review spec entry point
├─ global.json                      # pins the .NET SDK for every dotnet command in the repo
├─ docker-compose.yml               # (planned) postgres, redis, firebase emulators, pubsub emulator
└─ .github/workflows/
   ├─ server.yml                    # dotnet build + test; image, Terraform and deploy steps planned (§11)
   └─ client.yml                    # EditMode tests; PlayMode tests and the APK build planned (§11)
```

**How the contracts are shared.** Unity imports everything inside a package folder, so `dotnet build` output (`bin/`, `obj/`) must never appear in `shared/`. The shared folder holds only sources, `package.json`, the asmdef and Unity's `.meta` files; the server's `Durak.Contracts.csproj` lives in `server/src/` and pulls the sources in with a `Compile Include` glob. It targets netstandard2.1 with C# 9 and no implicit usings, so anything that builds on the server also builds in Unity.

**The only code shared by client and server is the contracts.** The rules engine (`Durak.Domain`) does *not* ship in the client — that's what makes it a thin client. The client doesn't need the rules: the server sends `AvailableActions`.

---

## 4. Client (Unity)

### 4.1 Layers and Modules

Each folder under `Scripts/` is its own **Assembly Definition**. The assemblies mirror the DI scopes:

```
Durak.Client.MainMenu ─┐
                       ├─► Durak.Client.Root ─► Durak.Client.UI ─► Durak.Client.Infrastructure ─► Durak.Client.Core ─► Durak.Contracts
Durak.Client.Gameplay ─┘
```

Each assembly also references everything below it directly. `Durak.Client.Editor` is Editor-only and holds tools, such as the UI art generator (§4.9).

- `MainMenu` and `Gameplay` don't reference each other. If match code tries to use a lobby service, it's a compile error, not a review comment.
- Anything both scopes need lives in `Root` or below. Shared UI (widgets, the window service, safe area, theme) lives in `UI`. `UI`, `MainMenu` and `Gameplay` reference uGUI and TextMeshPro (`Infrastructure` references TextMeshPro only to load its settings and fonts): a feature view holds its own `Image` and `TMP_Text` fields next to shared widgets.
- Third-party references: every client assembly references `UniTask` and `R3.Unity`; the R3 core DLL is auto-referenced. `VContainer` starts at `Infrastructure`, so `Core` stays free of the container. `Infrastructure` references the Input System (the back button); `Infrastructure`, `UI` and `Root` reference `LitMotion` (`UI` also `LitMotion.Extensions` for its uGUI bindings).
- Addressables (`Unity.Addressables`, `Unity.ResourceManager`, `UniTask.Addressables`) are referenced only by `Infrastructure`, which implements `IAssetProvider`. Scope assemblies load assets through that interface, so a raw `Addressables.LoadAssetAsync` outside `Infrastructure` doesn't compile.

### 4.2 DI Scopes (VContainer)

Three nested `LifetimeScope`s, modelled on nested `SceneContext`s in Zenject:

```mermaid
flowchart TD
    Root["RootLifetimeScope<br/>Bootstrap scene, lives for the whole app session"]
    MM["MainMenuLifetimeScope<br/>MainMenu scene"]
    GP["GameplayLifetimeScope<br/>Gameplay scene"]
    Root --> MM
    Root --> GP
```

Exactly one child scope is loaded at a time: MainMenu or Gameplay. A child scope sees everything in Root. Root sees nothing in the children, and MainMenu and Gameplay don't see each other.

#### What Goes Where

| Scope | Lifetime | Registers |
|---|---|---|
| **Root** | Whole app | Infrastructure: `ILogger` (Unity's `Debug.unityLogger`), `FrameProvider`, `IMotionScheduler`, `IAppLifecycle`, `ISceneFlow`, `IAudioService` and `ISoundBank` (one `AudioService`, with the `SoundCatalog` and `IRandom`), `IMusicPlayer`, and the `IAudioClipLoader` and `IAudioClock` both use, `IHapticsService`, `ILoadingScreen`, `IBackButton`, `FrameRatePolicy`. Player data: `IProfileModel`, `IWalletModel`, `ISettingsModel` and `ISettingsService` (one `SettingsService`). Planned: `IAppRestarter`, `IToastService`, `IServerClock`, `IInventoryModel`; Firebase: `IAuthService`, `IRemoteConfig`, `IAnalytics`, `ICrashReporter`, `IPushService`; network: `IApiClient`, `IRealtimeClient`, `IMessageRouter`, `IConnectionStatusModel`; cross-cutting: `INotificationService` (a "tournament starting" toast is needed both in the menu and in a match) |
| **MainMenu** | While the menu is open | `IAssetProvider` (every scene scope has its own), `IWindowService` with the settings window, `MainMenuNavigation`, `HeaderPresenter`, `WalletPresenter`, `TabBarPresenter`, `ContentPresenter`, `HomePresenter`; planned: `IMatchmakingService` + `MatchmakingPresenter`, `ITournamentsModel` + tournament and leaderboard presenters, `GlobalChatService` + `ChatPresenter`, `ProfilePanelPresenter`, `ShopPresenter`, `RewardsPopupPresenter` |
| **Gameplay** | One match | Planned, with the scope itself: `IAssetProvider`, `IWindowService`, `MatchEntry` (match parameters, passed in when the scene loads), `MatchModel`, `IMatchService`, `MatchEventApplier`, `AnimationQueue`, `CardViewPool`, `TablePresenter`, `HandPresenter`, `OpponentsPresenter`, `TurnTimerPresenter`, `QuickChatPresenter`, `MatchResultPresenter`, `ReconnectOverlayPresenter` |

`MatchEntry` is declared in `Durak.Client.Core`: `ISceneFlow` (Infrastructure) and `MatchmakingService` (MainMenu) both need the type, and only the Gameplay scope registers an instance. Any type handed from one child scope to another follows the same pattern.

Rule: **register in the narrowest scope a service can live in.** Root gets only what both children need or what must survive a scene switch. Example: the WebSocket connection must not drop when moving from the lobby into a match, so `IRealtimeClient` lives in Root.

#### How a Scope Is Created and Destroyed

1. **Bootstrap.** The `Bootstrap` scene is the only scene in Build Settings and is never unloaded. It holds one GameObject, `RootLifetimeScope`, and its serialized fields say how the game loads: the `SceneCatalog` (Addressable references to the child scenes), the `SoundCatalog` and the loading screen prefab. Everything else is created from code. A child scene builds nothing on its own, so in the Editor `PlayFromBootstrap` (`Durak.Client.Editor`) sets `EditorSceneManager.playModeStartScene` to Bootstrap: Play starts the whole app whichever scene is open.
2. **Initialization.** Root's entry point, `InitializationLogic` (`IAsyncStartable`), shows the loading screen, runs every registered `IInitializationStep` in registration order (Addressables, the TextMeshPro assets, the UI sounds and a local guest profile today; Firebase, sign-in and the WebSocket connection as they arrive), calls `ISceneFlow.GoToMainMenu` and hides the screen. A failed step is logged and stops the sequence. A step whose work the game can do without catches its own failure instead: `UiSoundsStep` logs it and the app starts silent. Cancellation of Root's own token, which happens when Root is destroyed, is not logged. An `OperationCanceledException` from a step's own timeout is a failure and is logged.
3. **Child scope.** `SceneFlow` loads the child scene additively through Addressables and makes it the active scene. The scene's root GameObject carries a `SceneLifetimeScope` subclass, which never builds itself on `Awake` because `autoRun` is forced off. `SceneFlow` then calls `Build()` inside `LifetimeScope.EnqueueParent(root)`, and data for the new scope, such as `MatchEntry`, goes in through `LifetimeScope.Enqueue(...)` around the same call. Parent and extra bindings are set for one synchronous call, not for the whole asynchronous load, and the order is explicit: scene loaded, scope built, entry points started.
4. When the scene unloads, its `LifetimeScope` is destroyed and disposes its container. Every `IDisposable` it created is disposed, and `IScopeLifetime` cancels its token, ending the scope's R3 subscriptions and UniTask operations.
5. After unloading, `Resources.UnloadUnusedAssets()` runs. Addressables handles loaded in the scope are released by its own `ScopedAssetProvider`.

```csharp
public sealed class RootLifetimeScope : LifetimeScope
{
    [SerializeField] private SceneCatalog _scenes;
    [SerializeField] private SoundCatalog _sounds;
    [SerializeField] private LoadingScreen _loadingScreen;

    protected override void Configure(IContainerBuilder builder) =>
        builder.InstallRoot(this, _scenes, _sounds, _loadingScreen);
}

public static class RootInstaller
{
    // Excerpt: RootInstaller.cs has the full list.
    public static void InstallRoot(this IContainerBuilder builder, LifetimeScope root, SceneCatalog scenes, SoundCatalog sounds, LoadingScreen loadingScreen)
    {
        builder.RegisterInstance(Debug.unityLogger).As<ILogger>();
        builder.RegisterScopeLifetime();

        builder.RegisterComponentInNewPrefab(loadingScreen, Lifetime.Singleton)
            .UnderTransform(root.transform)
            .As<ILoadingScreen>();

        builder.RegisterInstance(scenes);
        builder.Register<SceneFlow>(Lifetime.Singleton)
            .As<ISceneFlow>()
            .WithParameter<LifetimeScope>(root);

        builder.Register<AddressablesInitializationStep>(Lifetime.Singleton).As<IInitializationStep>();
        builder.Register<TextMeshProAssetsStep>(Lifetime.Singleton).As<IInitializationStep>();
        builder.Register<UiSoundsStep>(Lifetime.Singleton).As<IInitializationStep>();

        builder.RegisterInstance(UnityFrameProvider.Update);
        builder.RegisterInstance(MotionScheduler.UpdateIgnoreTimeScale);
        builder.Register<AppLifecycle>(Lifetime.Singleton).As<IAppLifecycle>();
        builder.Register<PlayerPrefsSettingsStore>(Lifetime.Singleton).As<ISettingsStore>();
        builder.Register<SettingsService>(Lifetime.Singleton).As<ISettingsModel, ISettingsService>();
        builder.RegisterEntryPoint<FrameRatePolicy>();
        builder.RegisterInstance(sounds);
        builder.Register<SystemRandom>(Lifetime.Singleton).As<IRandom>();
        builder.Register<AddressablesAudioClipLoader>(Lifetime.Singleton).As<IAudioClipLoader>();
        builder.Register<DspAudioClock>(Lifetime.Singleton).As<IAudioClock>();
        builder.RegisterEntryPoint<AudioService>().WithParameter(root.transform);
        builder.RegisterEntryPoint<MusicPlayer>().WithParameter(root.transform);
        builder.Register<HapticsService>(Lifetime.Singleton).As<IHapticsService>();
        builder.Register<BackButton>(Lifetime.Singleton).As<IBackButton>();

        builder.RegisterEntryPoint<InitializationLogic>();
    }
}
```

```csharp
public abstract class SceneLifetimeScope : LifetimeScope
{
    [SerializeField] private MusicPlaylist _music;

    protected override void Awake()
    {
        // SceneFlow builds the scope after the scene has loaded, with Root as its parent.
        autoRun = false;
        base.Awake();
    }

    protected sealed override void Configure(IContainerBuilder builder)
    {
        builder.RegisterScopeLifetime();
        builder.Register<ScopedAssetProvider>(Lifetime.Singleton).As<IAssetProvider>();
        if (_music)
        {
            builder.RegisterSceneMusic(_music);
        }

        ConfigureScene(builder);
    }

    protected abstract void ConfigureScene(IContainerBuilder builder);
}

public sealed class SceneFlow : ISceneFlow
{
    private readonly LifetimeScope _root;
    private readonly SceneCatalog _scenes;
    private AsyncOperationHandle<SceneInstance> _current;

    public UniTask GoToMainMenu(IProgress<float> progress, CancellationToken cancellation) =>
        Switch(_scenes.MainMenu, progress, cancellation);

    private async UniTask Switch(AssetReference scene, IProgress<float> progress, CancellationToken cancellation)
    {
        if (_current.IsValid())
        {
            await Addressables.UnloadSceneAsync(_current).ToUniTask(cancellationToken: cancellation);
            await Resources.UnloadUnusedAssets().ToUniTask(cancellationToken: cancellation);
        }

        _current = Addressables.LoadSceneAsync(scene, LoadSceneMode.Additive);
        var instance = await _current.ToUniTask(progress, cancellationToken: cancellation);
        progress.Report(1f);
        SceneManager.SetActiveScene(instance.Scene);

        var scope = FindScope(instance.Scene);
        using (LifetimeScope.EnqueueParent(_root))
        {
            scope.Build();
        }
    }
}
```

A Gameplay scope will follow the same pattern. `GoToGameplay(MatchEntry entry, ...)` will add `LifetimeScope.Enqueue(builder => builder.RegisterInstance(entry))` next to `EnqueueParent`:

```csharp
public sealed class GameplayLifetimeScope : SceneLifetimeScope
{
    [SerializeField] private HandView _hand;
    [SerializeField] private TableView _table;

    protected override void ConfigureScene(IContainerBuilder builder)
    {
        builder.Register<MatchModel>(Lifetime.Singleton);
        builder.Register<MatchService>(Lifetime.Singleton).As<IMatchService>();
        builder.Register<AnimationQueue>(Lifetime.Singleton);
        builder.RegisterEntryPoint<MatchEventApplier>();

        builder.RegisterViewPresenter<IHandView, HandView, HandPresenter>(_hand);
        builder.RegisterViewPresenter<ITableView, TableView, TablePresenter>(_table);

        builder.RegisterEntryPoint<GameplayEntryPoint>();
    }
}
```

`Lifetime.Singleton` in a child scope means "one instance per this scope": a new match gets a new `MatchModel`.

As Firebase, networking and player data arrive, each registers through an extension method on `IContainerBuilder` (`InstallFirebase()`, `InstallNetworking()`), one per feature, which keeps `Configure` short. Their startup work becomes `IInitializationStep`s.

**Why scope building is manual.** The Zenject habit is to let each scene's context build itself and to point it at its parent with a static "next parent" that stays set while the scene loads. VContainer supports that (`EnqueueParent` around `LoadSceneAsync`), but the static stays set across frames, and anything else that builds during the load would pick it up. Building by hand after the load keeps the static override to one synchronous call. It also makes the order testable: the scene and its views exist before any constructor runs.

#### Loading Screen

The loading screen is an overlay owned by Root, not a scene. `RootLifetimeScope` instantiates the prefab under itself, so the overlay lives in the Bootstrap scene and goes away with it on a soft restart. `ILoadingScreen` is `Show()`, `Hide()` and `IProgress<float>`. It covers startup and every scene switch, appears in the same frame because nothing has to load, and sits above every scene's UI: an overlay Canvas with sort order 1000 and a `GraphicRaycaster` that swallows input. Each initialization step counts as one stage of equal weight, and the scene load is the last stage. `ProgressRange` maps the scene's 0–1 onto that stage.

A separate loading scene was rejected. It has to load before it can show anything, it adds a load and an unload to every switch, and it needs camera and Canvas sorting coordinated across three scenes.

Bootstrap has no camera and no EventSystem. Each child scene brings its own Main Camera (with the AudioListener) and EventSystem, and only one child scene is loaded at a time.

#### IScopeLifetime: Subscription Lifetime

Each scope registers its own `IScopeLifetime`. A service or presenter receives the one that belongs to its scope: a Root singleton gets Root's, a match presenter gets Gameplay's. A subscription therefore lives exactly as long as its scope, and services don't have to implement `IDisposable` for the sake of one subscription.

```csharp
public interface IScopeLifetime
{
    CancellationToken Token { get; }
    void Add(IDisposable disposable);
}

public sealed class ScopeLifetime : IScopeLifetime, IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly CompositeDisposable _disposables = new();

    public CancellationToken Token { get; }

    public ScopeLifetime()
    {
        // Read once: the source is cancelled but never disposed, so a late reader still gets a cancelled token.
        Token = _cancellation.Token;
    }

    public void Add(IDisposable disposable) => _disposables.Add(disposable);

    public void Dispose()
    {
        try
        {
            _cancellation.Cancel();
        }
        finally
        {
            _disposables.Dispose();
        }
    }
}

public static class ScopeLifetimeExtensions
{
    public static T AddTo<T>(this T disposable, IScopeLifetime lifetime) where T : IDisposable
    {
        lifetime.Add(disposable);
        return disposable;
    }
}

// Durak.Client.Infrastructure.Scopes: Core doesn't reference the container.
public static class ScopeLifetimeRegistration
{
    public static void RegisterScopeLifetime(this IContainerBuilder builder) =>
        builder.Register<ScopeLifetime>(Lifetime.Singleton).As<IScopeLifetime>();
}
```

Root registers its lifetime in `InstallRoot`; `SceneLifetimeScope` registers one before calling the subclass's `ConfigureScene`, so no child scope can forget it. Anything added after `Dispose` is disposed at once, so a subscription made while the scope is closing doesn't leak. A token callback that throws during `Cancel` doesn't stop the subscriptions from being disposed.

Subscriptions that end before their scope (a popup, a list item) live on their own `CompositeDisposable` or `DisposableBag`, disposed when the element closes.

Rules:
- A Root singleton never holds references to child-scope objects and never takes callbacks from them. The other direction is fine: a menu presenter subscribes to `INotificationService` in Root and puts the subscription into its own `IScopeLifetime`.
- SDK wrappers with static events (Firebase Auth `StateChanged`, FCM `MessageReceived`) unsubscribe in `Dispose`. Otherwise, after a soft restart (below), handlers fire twice.
- The R3 Observable Tracker (an Editor window) shows live subscriptions. After Gameplay unloads, no match subscription should remain — a convenient leak check.

#### Passing Data Between Scopes

MainMenu and Gameplay can't see each other, so data is handed over explicitly on a transition:

- **MainMenu → Gameplay:** `MatchmakingService` receives `MatchFound` and calls `ISceneFlow.GoToGameplay(new MatchEntry(matchId, seats, rules))`. `MatchEntry` is registered in the Gameplay container through `LifetimeScope.Enqueue`.
- **Gameplay → MainMenu:** the match result is already on the server. `IProfileModel` in Root receives `ProfileChanged`, and the menu shows current data when it opens. For a "you won 120 coins" popup, `MatchResult` goes into a Root service, `IPendingRewards`, which the menu reads on start.
- **Reconnect on launch:** if `Welcome` carries `ActiveMatch`, `InitializationLogic` goes straight to `GoToGameplay`, skipping the menu.

#### Why There Is No Savegame Scope

Offline games with a local save often put a Savegame scope between Root and the scenes. It holds the models bound to one save and is rebuilt when the save changes (picking a cloud save in a conflict, signing into another account) without touching the SDKs and infrastructure in Root.

Durak has no local save: the server is the source of truth and the client keeps only a cache. A Savegame scope isn't needed. The problem it solves remains, though: after an account switch, no model or subscription of the previous player may survive.

With three scopes this is solved by a **soft restart**. On sign-out, account switch or a `SessionReplaced` message (signed in from another device), `IAppRestarter` loads the `Bootstrap` scene with `LoadSceneMode.Single`. Unity unloads every scene, the Root scope is destroyed with the player models and the connection, and a fresh Root starts from a clean slate. Account switches are rare, so an extra 1–2 seconds of loading is acceptable.

If switching accounts without a restart is ever needed, an intermediate `Session` scope can be added without a new scene: `root.CreateChild(...)` creates it from code, the player models and the WebSocket move there, and `SceneFlow` passes it to `EnqueueParent` instead of Root.

#### Zenject → VContainer Mapping

| Zenject | VContainer |
|---|---|
| `SceneContext` / `ProjectContext` | `LifetimeScope` |
| `MonoInstaller.InstallBindings()` | `LifetimeScope.Configure(IContainerBuilder)` |
| `Installer<T>.Install(Container)` | Extension method on `IContainerBuilder`, or `IInstaller` |
| `SceneContext.ParentContainers` | `LifetimeScope.EnqueueParent(parent)` |
| `SceneContext.ExtraBindingsInstallMethod` | `LifetimeScope.Enqueue(builder => ...)` |
| `BindInterfacesTo<T>().AsSingle()` | `Register<T>(Lifetime.Singleton).AsImplementedInterfaces()` |
| `IInitializable` / `ITickable` / `IDisposable` | `RegisterEntryPoint<T>()` + `IInitializable` (runs inside `Build`) / `IStartable` / `IAsyncStartable` / `ITickable`; `IDisposable` runs when the scope is destroyed |
| `.NonLazy()` | `RegisterEntryPoint<T>()` or `builder.RegisterBuildCallback(...)` |
| `Container.Instantiate<T>()` | `IObjectResolver.Resolve<T>()` / `Instantiate(prefab)` with injection |
| `PlaceholderFactory` | `Func<TParam, T>` via `RegisterFactory` |
| `MessageBroker` (UniRx) | No global bus: a service exposes `Observable<T>` and consumers inject it; server messages are dispatched by `IMessageRouter` |

For IL2CPP builds, the VContainer Source Generator will wire dependencies with generated code instead of reflection. It is not installed yet.

### 4.3 App Flow (State Machine)

```mermaid
stateDiagram-v2
    [*] --> Bootstrap
    Bootstrap --> Auth: Firebase init, Remote Config fetch
    Auth --> Connect: ID token received
    Connect --> MainMenu: WebSocket Hello/Welcome
    Connect --> Gameplay: Welcome.ActiveMatch (reconnect to a running match)
    MainMenu --> Matchmaking: QueueJoin
    Matchmaking --> Gameplay: MatchFound
    Gameplay --> MainMenu: MatchEnded → Results → exit
    Connect --> ForceUpdate: protocol version not supported
    MainMenu --> Connect: connection lost
    Gameplay --> Reconnecting: connection lost
    Reconnecting --> Gameplay: Snapshot received
    MainMenu --> Bootstrap: account switch (soft restart)
```

`Bootstrap`, `Auth` and `Connect` run in Root as `IInitializationStep`s of `InitializationLogic`. `MainMenu` and `Gameplay` are separate child scopes.

### 4.4 MVP

- **Model** — a read-only client-side projection of server state built on **R3**: `ReactiveProperty<T>` inside, `ReadOnlyReactiveProperty<T>` outside. Lists are `ReadOnlyReactiveProperty<IReadOnlyList<T>>`, replaced as a whole; an append-heavy list such as chat also exposes an `Observable<T>` of added items, so the view adds one row instead of rebuilding. The match model is written only by `MatchEventApplier`, which applies server events.
- **View** — a "dumb" `MonoBehaviour`: UI references, animations, input as `Observable<T>`. It implements an interface (`IHandView`), so the presenter is testable without Unity.
- **Presenter** — plain C#, created by VContainer. It subscribes to the Model and the View, sends intents to `IMatchService`, and puts subscriptions into its scope's `IScopeLifetime`.
- A presenter that paints state implements `IInitializable`, not `IStartable`: VContainer runs `Initialize` inside `Build`, while `Start` waits for the next player-loop tick, so the first rendered frame would still show the prefab's sample text. `ReadOnlyReactiveProperty` emits its current value on subscribe, so subscribing in `Initialize` is enough to paint the start state.
- A pair registers in one line: `builder.RegisterViewPresenter<IHandView, HandView, HandPresenter>(_hand)` (`Durak.Client.Infrastructure.Mvp`), which wraps `RegisterComponent(view).As<TViewInterface>()` and `RegisterEntryPoint<TPresenter>()`.

```csharp
public sealed class MatchModel : IDisposable
{
    private readonly ReactiveProperty<IReadOnlyList<Card>> _myHand = new(Array.Empty<Card>());
    private readonly ReactiveProperty<AvailableActions> _availableActions = new(Durak.Contracts.AvailableActions.None);

    public ReadOnlyReactiveProperty<IReadOnlyList<Card>> MyHand => _myHand;
    public ReadOnlyReactiveProperty<AvailableActions> AvailableActions => _availableActions;

    internal void ApplySnapshot(MatchSnapshot snapshot)
    {
        _myHand.Value = snapshot.MyHand;
        _availableActions.Value = snapshot.AvailableActions;
    }

    public void Dispose()
    {
        _myHand.Dispose();
        _availableActions.Dispose();
    }
}

public sealed class HandPresenter : IInitializable
{
    private readonly IHandView _view;
    private readonly MatchModel _model;
    private readonly IMatchService _match;
    private readonly IScopeLifetime _lifetime;

    public HandPresenter(IHandView view, MatchModel model, IMatchService match, IScopeLifetime lifetime)
    {
        _view = view;
        _model = model;
        _match = match;
        _lifetime = lifetime;
    }

    public void Initialize()
    {
        _model.MyHand
            .Subscribe(_view, static (hand, view) => view.Rebuild(hand))
            .AddTo(_lifetime);

        _model.AvailableActions
            .Subscribe(_view, static (actions, view) => view.HighlightPlayable(actions))
            .AddTo(_lifetime);

        _view.CardTapped
            .Where(_model, static (card, model) => model.AvailableActions.CurrentValue.CanPlay(card))
            .Subscribe(this, static (card, self) => self.Play(card))
            .AddTo(_lifetime);
    }

    private void Play(Card card) => _match.PlayCardAsync(card, _lifetime.Token).Forget();
}
```

#### UniRx → R3 Differences

| UniRx | R3 |
|---|---|
| `IObservable<T>` | `Observable<T>` (abstract class) |
| `IReadOnlyReactiveProperty<T>` | `ReadOnlyReactiveProperty<T>`; the value is `CurrentValue` |
| `ReactiveCollection<T>` | `ReactiveProperty<IReadOnlyList<T>>`, plus an `Observable<T>` of added items where the list grows one item at a time |
| `SubscribeWithState(state, ...)` | `Subscribe(state, static (x, s) => ...)`; `Where` and `Select` have state overloads too |
| `MessageBroker` | `Observable<T>` on the service that owns the event |
| An exception in a subscriber completes the stream | It doesn't: it goes to `OnErrorResume` and the stream keeps going |
| `Scheduler` | `TimeProvider` and `FrameProvider`. In tests, `FakeTimeProvider` checks the turn timer without real waiting |

**Installation.** Everything comes through the Unity Package Manager. Addressables (`com.unity.addressables`) comes from the Unity registry; `client/Packages/manifest.json` declares two scoped registries. OpenUPM (`package.openupm.com`) serves VContainer (`jp.hadashikick.vcontainer`), UniTask (`com.cysharp.unitask`), R3's Unity integration (`com.cysharp.r3`: `FrameProvider`, Observable Tracker, `AddTo(Component)`) and LitMotion (`com.annulusgames.lit-motion`), the tween library behind window and widget animations. The UnityNuGet registry (`unitynuget-registry.openupm.com`, scope `org.nuget`) serves NuGet packages as UPM packages: the R3 core (`org.nuget.r3`) and its dependencies. So far that means no NuGetForUnity and no DLLs committed under `Assets/`; versions are pinned in `packages-lock.json`. The Firebase SDK and MessagePack are not installed yet. If either can't come from a registry, the exception is recorded here.

### 4.5 The Model Updates at Once, the Visuals in Sequence

A key detail of a thin client: server events arrive faster than animations play. The fix is an `AnimationQueue`:

1. `MatchEventApplier` receives `CardPlayed` and updates `MatchModel` immediately, so the logical state is always current.
2. In parallel, it enqueues a visual command, `PlayCardAnimation`, in `AnimationQueue`.
3. The queue plays commands one after another with `UniTask`. Player input is blocked while the queue is busy and it isn't the player's turn.
4. On reconnect or `Snapshot`, the queue is cleared and the View rebuilds from the model instantly.

### 4.6 Client Networking

```
IRealtimeTransport   ← ClientWebSocket (System.Net.WebSockets, works under IL2CPP)
      ↑
RealtimeClient       ← Envelope, seq/ack, heartbeat, reconnect with exponential backoff + jitter,
                        request/response by CorrelationId → UniTask<TResponse>
      ↑
MessageRouter        ← dispatches S2C messages into typed Observable<T> streams
      ↑
MatchService / ChatService / NotificationService
```

- Serialization: **MessagePack-CSharp** (source generator, AOT-safe). Debug builds can switch to JSON to read the traffic.
- Every async API is `UniTask` with a `CancellationToken` tied to its scope.
- REST: `UnityWebRequest` + UniTask, `Authorization: Bearer <Firebase ID token>`, retries on 5xx and timeouts.
- A local profile cache (JSON + version) gives an instant start; the server remains the source of truth.

### 4.7 Addressables

Every group uses the **Content Directory** schema, not the AssetBundle-based *Content Packing & Loading* schema. Content directories are Unity 6's newer content format: Addressables mounts a directory on first use (`ContentLoadManager.RegisterContentDirectory`) and keeps the mount until it shuts down. Assets and scenes load from it without the AssetBundle layer. The runtime path is compiled under `ENABLE_CONTENT_DIRECTORIES`.

Content directories don't support remote loading or a CDN, so **all content ships inside the APK**. The game doesn't need downloadable content yet: the asset set is small and a new APK is cheap for a sideloaded portfolio build. Addressables still earns its place: loading by address and label, reference counting, and per-scope release.

| Group | Contents |
|---|---|
| `Scenes` | Child scenes loaded by `SceneFlow`: `MainMenu`, later `Gameplay`. The default group |
| `Boot` | `TMP Settings` (address `TMP Settings`) and every game font asset under `_Project` (address = asset name, label `tmp_font`), loaded before the menu. The loading screen is referenced directly by the Bootstrap scene, not loaded through Addressables |
| `Core` | The `UI_Common` sprite atlas (address `UI_Common`), window prefabs (address = prefab name, `Window_Settings`) and the UI sound effects (address = clip name, `Sfx_Click`), loaded by GUID through the `SoundCatalog`; later the base deck and table |
| `Music` | Background music tracks (address = clip name, `Music_MainMenu`), loaded by `MusicPlayer` one track at a time and released when the track stops |
| `Cosmetics` *(planned)* | Card backs, tables, avatars |
| `Events` *(planned)* | Themed live-ops event content (label `event_<id>`) |

- The UI sound effects are explicit entries of `Core` because the `SoundCatalog` loads them by GUID through `AssetReference`s, and an `AssetReference` resolves only to an Addressable entry.
- The `UI_Common` sprite atlas is an explicit entry of `Core`, so the MainMenu scene (`Scenes`) and the window prefabs (`Core`) share one copy instead of each pulling it in as a dependency. The loading screen, which is built into the player, must not use its sprites, or the atlas would ship twice.
- A themed event ships in the APK ahead of time and stays hidden until Remote Config switches it on. Content for an event nobody planned needs a new APK.
- There is no catalog update on start and no download step.
- If downloadable content becomes necessary, it needs AssetBundle-based remote groups served from Cloud Storage behind Cloud CDN. That is a new decision and gets its own ADR. Code above `IAssetProvider` doesn't change: it loads by address or label either way.
- Assets are accessed only through `IAssetProvider`. Each scene scope registers its own `ScopedAssetProvider`, which keeps every handle it loads and releases them all when the scope is disposed; Addressables counts the references.
- Some Root services call Addressables directly, because what they load doesn't follow a scope's lifetime; all of them live in `Infrastructure`:
  - `AddressablesInitializationStep` initializes Addressables before anything loads.
  - `SceneFlow` loads each child scene and unloads it on the next switch, since the scene's own scope cannot release the scene it lives in.
  - `TextMeshProAssetsStep` loads the fonts and keeps them for the app's lifetime.
  - `AddressablesAudioClipLoader` holds one handle per clip: a music track is released when it stops, a sound group when its handle is disposed.

### 4.8 Firebase on the Client

| Service | Used for |
|---|---|
| Auth | Anonymous sign-in + linking a Google account. The ID token goes to the server |
| Crashlytics | Crashes and non-fatals (protocol errors, desyncs) |
| Analytics | Funnel: install → first match → first win → tournament join. Exported to BigQuery |
| Remote Config | Feature flags, reward balance, event toggles, `min_client_version` |
| Cloud Messaging | Push: "tournament starts in 10 minutes", "a friend messaged you" |

### 4.9 UI (uGUI)

The UI is standard uGUI with TextMeshPro. Screens and windows are assembled from shared widget prefabs, so a new window is mostly composition.

**Canvases.**
- Each child scene has one Screen Space – Camera canvas for its main screen, at sort order 0.
- Every window is a prefab with its own Canvas, so redrawing a window doesn't rebuild the screen under it. Windows are instantiated under a full-screen `Windows` rect at the end of the scene canvas, so their canvases are nested and inherit its camera and scaling; `IWindowService` turns on override sorting and gives them sort orders from 100 in steps of 10. The loading screen stays above everything at 1000.
- `CanvasScaler` on every canvas, the loading screen's included: Scale With Screen Size, reference 1080×2340, match height (1). The vertical scale is the same on every phone and the extra or missing aspect goes into the width: the canvas is 2340 units tall, 1003 units wide on a 21:9 phone, 1316 on 16:9 and 1755 on a 4:3 tablet. Layouts therefore lay out vertically in fixed units and stretch horizontally: panels and bars anchor to both sides, text that shares a row with buttons takes the width left over and ends in an ellipsis or shrinks (`PlayerHeader` name, `CurrencyPill` amount), and the level bar gives up width down to a minimum through a `HorizontalLayoutGroup`, next to a level label of fixed width that fits three digits. A layout must still work at 1003 units wide.
- `SafeAreaFitter` anchors its `RectTransform` to `Screen.safeArea`, per edge (`SafeAreaEdges`), so a background can run under the notch while content stays clear of it. It recalculates when its rect changes, for a few frames after it is enabled (some Android devices report the cutout late) and when the app regains focus, never every frame, and only applies a value that differs from the last one. The anchor math is `SafeAreaAnchors.Compute`, covered by EditMode tests.

**Windows.**
- `IWindowService` is registered in each child scope, not in Root, because a Root singleton may not hold child-scope objects: `builder.RegisterWindowService(windowsRoot)`. Root provides `IBackButton` (an `Observable<Unit>` of the Android back action, which the Input System reports as Escape); the window service closes the top window on it. With no window open the press is ignored until a screen needs it.
- A window registers in its feature's installer, `builder.RegisterWindow<ISettingsView, SettingsView, SettingsPresenter>(address)`; the settings window wraps that as `RegisterSettingsWindow()`. There is no central list of every window. A presenter type identifies its window, so a second window for the same presenter fails when the scope is built.
- `OpenAsync<TPresenter>(cancellation)` loads the prefab through `IAssetProvider` on first use, instantiates it through the scope's resolver (so widgets inside it get their dependencies) and binds it in a child container that holds only its view and presenter. The instance is kept, hidden, until the scope ends; opening it again reuses it. Opening a window that is already open does nothing.
- Opens and closes run one at a time, in the order they were asked for (`TransitionGate`); each starts in the same frame the previous one ends. A close decides which window it closes when its turn comes, so a back press during a load closes the window that was loading. A window opens one sort step above the current top window.
- An open stops when its caller's token or the scope ends. If it stops, or the presenter throws, after the window was shown, the window is hidden and removed from the open list, so it can open again. A window is instantiated inactive and injected before its components wake up; an instance that fails to inject or bind is destroyed. A close always hides the window, even if one of its subscriptions throws while it is disposed; the failure is logged through `ILogger`.
- A window presenter implements `IWindowPresenter.Open(CompositeDisposable untilClosed)`. Everything it subscribes for one opening goes into `untilClosed`, which the service disposes when the window closes, so a closed window neither reacts to input nor follows its model; the next opening shows the model's current state.
- `Window_Popup` (`Prefabs/UI/Windows`) carries the Canvas, `GraphicRaycaster`, `CanvasGroup` and `WindowFrame`, a scrim and a `Panel` that sizes itself to its content (900 units wide, so it fits the narrowest 1003-unit screen) with a title row and a close button. The scrim and the close button both close the window. Concrete windows are prefab variants of it (`Window_Settings`). `Window_Fullscreen` comes with the first full-screen window.
- `WindowFrame` fades the window in and scales the panel up with LitMotion (0.2 s), and reverses that on close (0.15 s). While it animates the `CanvasGroup` is not interactable but still blocks raycasts, so a tap neither reaches the screen behind nor closes the window halfway. In performance mode windows appear and disappear at once.
- Window motions run on the `IMotionScheduler` from Root (Update, ignoring time scale); tests drive them with a `ManualMotionDispatcher`. `WindowFrame` and `UiSwitch` keep their motion handles and cancel them on destroy instead of using LitMotion's `AddTo(MonoBehaviour)`, which leaves one destroy callback per motion until the object dies.

**Widgets.**
- Widgets are composed around standard uGUI controls rather than subclassing them. A widget's view exposes `Observable<T>` and methods such as `SetAmount(long)`, never a raw `Button` or `Slider`. A screen's view interface hands out the widget interfaces (`ICurrencyPillView`, `ITabBarView`, `ISliderView`, `ISwitchView`, `IPlayerHeaderView`, `IBadgeView`), so presenters are tested against fakes.
- Input only reports intent. `TabBar.TabClicked`, `UiSlider.ValueChanged` and `UiSwitch.Changed` fire for the player's input; the presenter writes the model, and the model drives `Select`, `SetValue` or `SetOn`, which change the widget without raising its event. A widget therefore needs no `Awake` and keeps no state of its own beyond what it shows. A presenter that declines an input calls the setter again with the model's value; the switch shows nothing of a tap until then, while a dragged slider handle snaps back.
- Prefabs live in `Prefabs/UI/Widgets`: buttons (`Button_Primary`, `Button_Secondary`, `Button_Round` and its `Button_Close` variant, `Button_GoldSquare`), `Panel` and `Panel_Inset`, `Badge`, `ProgressBar`, `CurrencyPill`, `PlayerHeader`, `TabButton` and `TabBar`, `UiSlider`, `UiSwitch`, `SettingsRow_Slider` and `SettingsRow_Switch`, `Card`, and the text presets `Text_Title`, `Text_Body`, `Text_Label` and `Text_Caption`. Larger widgets nest smaller ones, so a change to `Button_GoldSquare` reaches every pill. The text presets stand in for a TMP style sheet: a new label starts as an instance of one of them.
- A widget gets its own presenter, created by a factory from its parent presenter, only when it has its own logic and is used in more than one place (the gold pill's "+" opens the shop).
- `ButtonFeedback` sits next to the `Selectable` of every tappable widget (`Button_*`, `TabButton`, `UiSwitch`). On a click of an interactable control it taps `IHapticsService` and plays its `SoundId` through `IAudioService`: `Click` on buttons, `Tab` on tabs, `Toggle` on the switch, `None` for silence. It receives both by method injection: widgets in a window get them from `IObjectResolver.Instantiate`, and the MainMenu scope injects its scene canvas through `autoInjectGameObjects`.
- `ISwitchView.SetOn(on, animate)` slides the knob with LitMotion (0.15 s). A hidden switch, or one told not to animate, jumps straight to its place, so a window paints its initial state without motion; the settings presenter passes `animate: false` in performance mode.

**Main menu.**
- The MainMenu scene holds one canvas: the felt and its noise run under the notch; inside `SafeAreaFitter` sit the header (`HeaderView`: the `PlayerHeader` widget, chat and settings buttons), the wallet (`WalletView`: two `CurrencyPill`s), the content area (`ContentView`) and the `TabBar`. `MainMenuLifetimeScope` holds the views and calls `InstallMainMenu`.
- `MainMenuNavigation` owns the current tab (`MainMenuTab`, whose order is the tab bar's, left to right; an EditMode test taps each tab of the `TabBar` prefab and fails if it reports another index). `TabBarPresenter` turns a tap into `Open`, and the selection follows the model. `ContentPresenter` shows `HomeView` on the Home tab and a "Coming soon" placeholder on the others until their screens exist.
- The header and the wallet read Root's `IProfileModel` and `IWalletModel`. Points are the player's rating (`PlayerProfile.Rating`), gold is the coin balance, and the gold pill's "+" opens the Shop tab. Until sign-in exists, `GuestProfileStep` (Root) fills both models with a local guest profile; the server's profile replaces it later, with no change to the presenters.
- The settings button opens the settings window; a failed open is logged through `ILogger`. Quick match, Change rules and chat only log for now: they come with matchmaking, rules and chat.

**Settings.**
- `SettingsService` (Infrastructure, registered in Root) owns the settings and implements both `ISettingsModel` (read-only reactive properties: music and effects volume from 0 to 1, vibration, performance mode) and `ISettingsService` (the setters, which clamp volumes). Readers depend on the model; only the settings window writes through the service.
- They live on the device, not in the player's profile: `PlayerPrefsSettingsStore` (`ISettingsStore`) loads them when the service is built. A slider reports every frame of a drag, so the service saves once nothing has changed for 30 frames (`DebounceFrame` on the injected `FrameProvider`). It also saves unsaved changes when the app loses focus (`IAppLifecycle.Backgrounded`), because Android may kill a backgrounded app without quitting it, and on dispose.
- `SettingsPresenter` binds `ISettingsView` (two `ISliderView`s, two `ISwitchView`s) to the model and the service. The window is `Window_Settings`, opened from the header's settings button.
- `HapticsService` (Root) taps only while vibration is on, through `IVibrator`: `AndroidVibrator` calls `Vibrator.vibrate(VibrationEffect.createOneShot(…))` over JNI on a device (API 26 is the minimum SDK), and `SilentVibrator` stands in for it in the Editor. `VibratePermission` (an `IPostGenerateGradleAndroidProject` callback in `Durak.Client.Editor`) adds `android.permission.VIBRATE` to the generated manifest.
- Performance mode lowers `Application.targetFrameRate` from 60 to 30 (`FrameRatePolicy`, Root) and turns off window and switch animations. Effects added later (card flights, particles) read the same flag.

**Sound effects.**
- Every sound effect has a `SoundId` and one entry in the `SoundCatalog` asset (`Configs/Audio/SoundCatalog.asset`, given to Root by the Bootstrap scene). An entry lists its variants (an Addressable clip with its own volume and pitch), a minimum interval between two plays, and a `SoundGroup`. Code and prefabs name sounds, never clips: `ButtonFeedback` and `WindowFrame` serialize a `SoundId`, so a designer changes, adds or rebalances clips in one asset. `SoundId` and `SoundGroup` are serialized by value: append only.
- `IAudioService.Play(SoundId)` (`AudioService`, Root) picks a variant through `IRandom`, skips a repeat that comes sooner than the entry's minimum interval on `IAudioClock` (a clock that went back never holds a sound), and plays it on the next of eight `AudioSource`s under the Root object, so overlapping sounds don't cut each other off and each keeps its own pitch. The voices' volume is the variant's volume times the effects volume. `None` plays nothing; a sound whose group isn't loaded logs a warning and plays nothing. A catalog that names a sound twice fails when Root is built.
- Clips load per group through `ISoundBank.LoadAsync(group)` (the same `AudioService`), which returns a handle that releases the group's clips and stops the voices still playing them. Loading a group that is loaded or still loading is an error; a load that fails or is cancelled releases what it loaded. `UiSoundsStep`, an initialization step after the fonts, loads `Ui` and keeps it for the app's lifetime. If that load fails, the step logs it and the app starts without UI sounds rather than staying on the loading screen. The Gameplay scope will load `Gameplay` when it is built and dispose of the handle with the scope.
- An EditMode test fails if a `SoundId` other than `None` has no entry or more than one, if a variant's clip isn't Addressable, if a widget prefab or the popup window plays no sound or one outside the `Ui` group, if a `Ui` clip doesn't preload its audio data on Android, or if the Bootstrap scene doesn't give Root the catalog. `Ui` clips preload their audio data, so the first click doesn't decode on the main thread.
- `WindowFrame` plays its `WindowOpen` and `WindowClose` sounds through `WindowService` as the window starts to show and to hide.
- Clips: `Sfx_Click`, `Sfx_Tab` and `Sfx_Toggle` come from Kenney Interface Sounds (CC0, licence in `Audio/UI/Kenney`); `Sfx_WindowOpen` and `Sfx_WindowClose` from Pixabay (Pixabay Content License, source and licence in `Audio/UI/License.txt`).

**Music.**
- Each scene picks its music in a `MusicPlaylist` asset (`Configs/Audio`, `Music_MainMenu`): Addressable tracks in play order and a crossfade length. A designer changes or reorders tracks in the asset; the player only sets the music volume. `Music_MainMenu.mp3` comes from Pixabay (Pixabay Content License, source and licence in `Audio/Music/License.txt`).
- `SceneLifetimeScope` has a `_music` field. When it is set, the scope registers `SceneMusic`, an entry point that hands the playlist to `IMusicPlayer` once the scope is built, so `MainMenu` and the future `Gameplay` scope get music the same way, without code of their own.
- `MusicPlayer` (Root) outlives scenes, so music crossfades across a scene change instead of stopping with the old scope. It owns two `AudioSource`s and crossfades between them on the `IMotionScheduler`: the new track fades in while the old one fades out, then the old one stops and its Addressables handle is released. One track loops; several play in order and wrap around. An empty playlist fades the music out.
- `Play` copies the playlist into a `PlaylistContent` (track keys and crossfade length), so Root keeps no reference to the scene's asset after the scene unloads. A playlist with the same content as the one playing changes nothing, even when it is another instance, as after reloading the same scene.
- The next track's crossfade starts a crossfade length before the current track ends, timed on `IAudioClock` (`AudioSettings.dspTime`), which follows the audio output rather than frame time, so a frame-time jump after the app returns from the background doesn't cut a track short. The player checks the clock every 0.1 s (`ClockPollSeconds`). The DSP clock can restart when the audio output device changes; a clock that has gone back since the current track started counts as overdue, so the next track starts instead of the music running out.
- A new playlist that arrives during a crossfade first fades the quieter channel out over 0.15 s (`InterruptFadeSeconds`) instead of cutting it, then crossfades from the louder one.
- Tracks load through `IAudioClipLoader` (`AddressablesAudioClipLoader`), one at a time, as streaming Vorbis, so only the playing tracks stay in memory. Effects are mono ADPCM, decompressed on load. A track that fails to load is logged and skipped. If no track of a playlist loads, the louder track keeps playing, looped, at full volume, and the same playlist can be requested again. A track that finishes loading, or fails, after the player moved on is released at once and changes nothing; so is a track that was loaded while the quieter channel was still fading out.

**Theme.**
- Colours are tokens (`ThemeColor`) resolved by a `UiTheme` asset (`Configs/UI/UiTheme.asset`). A `ThemeGraphic` component applies a token to any `Graphic`, text included. At runtime it applies on enable, and again when `SetToken` switches the token (tab selection). In the Editor, editing the theme reapplies it at once to graphics that own their colour in open scenes and in Prefab Mode, through Undo. A graphic inside a prefab instance is left alone unless the instance already differs from its source (its colour, token or theme is overridden, or the `ThemeGraphic` was added on the instance): it takes the colour from its prefab asset, and `ThemePrefabUpdater` updates the prefab assets that use the theme when the theme asset is saved, skipping the prefab open in Prefab Mode, which the live reapply covers; that prefab is brought up to date when its stage closes, so discarding its edits doesn't leave old colours behind. Known limit: only the current stage is skipped, so an outer prefab still open behind a nested one opened in context can be rewritten by a theme save while it holds unsaved edits. A colour override is therefore written only where the token or theme is already overridden. A token missing from the theme shows magenta in the Editor. `ThemeColor` is serialized by value: append only.
- `UiTheme.Set` is internal, visible only to the Editor tools and tests: at runtime the theme is read-only.
- Gradients, borders and shadows are baked into sprites, which are then drawn untinted.
- Fonts: Lilita One for display text and numbers, Rubik for everything else (SIL OFL, licences next to the TTFs in `Art/UI/Fonts`). Each weight is a static TextMeshPro SDF font asset with ASCII, Latin-1 and common typographic symbols in a 1024² atlas, so nothing is rasterized at runtime and playing in the Editor never rewrites a font asset. Rubik Regular is the TMP default; Lilita One falls back to Rubik Bold for the glyphs it lacks. Neither covers Cyrillic yet: a Russian build adds Cyrillic font assets as fallbacks. TMP Essential Resources (shaders and settings) live in `Assets/TextMesh Pro`.
- No TextMeshPro asset is in a `Resources` folder. Everything in `Resources` ships in the player whether used or not, and `TMP Settings` there would drag its default font into the player while the scenes that use it carry a second copy in their Addressables group. Instead `TMP Settings` and the font assets sit in the `Boot` group, and `TextMeshProAssetsStep` (Root, after the Addressables step) loads them asynchronously and keeps them for the app's lifetime. It then answers TMP's own `Resources.Load("TMP Settings")` through a `ResourcesAPI` override (`TextMeshProSettingsResources`) and `<font="Name">` tags through `TMP_Text.OnFontAssetRequest` (`TextMeshProFontCatalog`), both undone on dispose. Nothing may show TMP text before that step: the loading screen doesn't use TMP. In the Editor, `EditorTextMeshProSettings` installs the same override backed by the AssetDatabase; Play Mode replaces it and restores it on exit. A new font asset under `_Project` goes into `Boot` with the `tmp_font` label; an EditMode test fails otherwise. The LiberationSans assets of TMP Essential Resources stay out of every group: only TMP's sample shader graphs reference them, so they never ship. Another EditMode test fails if a scene in Build Settings (today only `Bootstrap`, with the loading screen) depends on a TMP asset or a TMP text component, since those scenes show before the step has run. Sprite assets for `<sprite>` tags would follow the same path through `OnSpriteAssetRequest`.

**Art pipeline.** `Durak/UI/Generate Art` (`Durak.Client.Editor`) draws every UI sprite procedurally from `UiSpriteCatalog`, which records each shape's size, radius, gradient, border, highlight, shadow and 9-slice border; the felt background and its tiling noise come from `FeltTextures`. It also rasterizes the icons, sets the import settings of the sprites and textures, creates the theme asset if it is missing, adds default colours for tokens the asset lacks without overwriting existing ones, and builds the `UI_Common` sprite atlas (ASTC 4×4 on Android). Icons and suits are drawn as SVG in `client/ArtSource/UI/`, which is gitignored: the generator tessellates them with Unity's vector graphics module, rasterizes them on the CPU into 128 px PNGs under `Art/UI/Icons` and `Art/UI/Suits`, and only the PNGs are committed. Without the sources, as in a fresh clone, the generator keeps the committed PNGs. Rerunning the generator is safe: files are overwritten in place, so GUIDs and references stay.

---

## 5. Client-Server Protocol

### 5.1 Channels

| Channel | Transport | Used for |
|---|---|---|
| REST `https://api.../v1/*` | HTTPS + JSON | Profile, progress, inventory, shop, tournament list, match history, config |
| Realtime `wss://api.../ws` | WebSocket + MessagePack | Matchmaking, gameplay, chat, presence, notifications, `ProfileChanged` |

### 5.2 Envelope

```csharp
[MessagePackObject]
public sealed record Envelope(
    [property: Key(0)] ushort Type,          // MessageType enum
    [property: Key(1)] uint Seq,             // sender's sequence number
    [property: Key(2)] uint Ack,             // last Seq received from the peer
    [property: Key(3)] Guid? CorrelationId,  // for request/response
    [property: Key(4)] byte[] Payload);
```

Positional records compile in Unity and on netstandard2.1 because `shared/Durak.Contracts/Runtime/IsExternalInit.cs` provides the compiler type they need.

### 5.3 Messages

**Client → Server**

| Message | Fields |
|---|---|
| `Hello` | `ProtocolVersion`, `IdToken`, `ResumeMatchId?`, `LastServerSeq?` |
| `QueueJoin` / `QueueLeave` | `Mode` (Podkidnoy / Perevodnoy), `Players` (2–6), `Stake` |
| `Attack` | `Card` |
| `Defend` | `AttackCard`, `Card` |
| `Transfer` | `Card` (transfer variant) |
| `ThrowIn` | `Card` |
| `Take` | — |
| `Done` | — ("beaten" / pass) |
| `ChatSend` | `ChannelId`, `Text` |
| `Emote` | `EmoteId` (in a match, only quick phrases and emotes) |
| `Ping` | `ClientTime` |

**Server → Client**

| Message | Fields |
|---|---|
| `Welcome` | `ServerTime`, `PlayerId`, `ActiveMatch?` |
| `UpdateRequired` | `MinVersion`, `StoreUrl` |
| `MatchFound` | `MatchId`, `Seats`, `Rules` |
| `MatchSnapshot` | Full state *for this player*: own hand, opponents' card counts, table, trump, deck size, whose turn, `TurnDeadline`, `AvailableActions` |
| `MatchEvent` | `CardsDealt` (own cards face up, others as counts), `CardPlayed`, `CardsTaken`, `TableCleared`, `TurnChanged`, `PlayerDisconnected`, `BotTookOver`, + new `AvailableActions` |
| `MatchEnded` | `Places`, `Durak`, `RatingDelta`, `Rewards` |
| `ChatMessage` / `ChatHistory` | `ChannelId`, `From`, `Text`, `Timestamp` |
| `Notification` | `TournamentStarting`, `FriendOnline`, `RewardGranted`, … |
| `ProfileChanged` | `Version` → the client calls `GET /profile` or applies a delta |
| `Reconnect` | The server asks the client to reconnect (planned pod shutdown) |
| `Error` | `Code`, `CorrelationId`, `Message` |
| `Pong` | `ClientTime`, `ServerTime` (clock sync for timers) |

### 5.4 Match Sequence

```mermaid
sequenceDiagram
    participant C as Client
    participant G as Gateway (/ws)
    participant P as PlayerGrain
    participant MM as MatchmakerGrain
    participant M as MatchGrain

    C->>G: Hello(protocolVersion, idToken)
    G->>G: verify Firebase ID token
    G->>P: Attach(connectionObserver)
    G-->>C: Welcome
    C->>G: QueueJoin(Podkidnoy, 2 players)
    G->>MM: Enqueue(playerId, rating)
    MM->>M: Create(seats, rules, seed)
    M-->>P: MatchFound
    P-->>C: MatchFound
    M-->>C: MatchSnapshot (via PlayerGrain → observer)
    C->>G: Attack(7♥) [corrId]
    G->>M: Execute(playerId, Attack(7♥))
    M->>M: Domain.Validate + Apply
    M-->>C: MatchEvent(CardPlayed) to every player
    Note over M: opponent's turn timer expires
    M->>M: auto-Take or a bot takes over
    M-->>C: MatchEnded(places, ratingDelta, rewards)
    M->>P: ApplyResult (idempotent by MatchId)
```

### 5.5 Connection Reliability

- **Heartbeat:** `Ping` every 5 s; disconnect after 15 s without a reply.
- **Reconnect:** the seat is held for N seconds (the turn timer keeps running). The client reconnects with `Hello(ResumeMatchId, LastServerSeq)` and receives a `MatchSnapshot`. A snapshot is simpler and more reliable than replaying missed events.
- **Planned disconnects.** The GCP load balancer caps a WebSocket's life at the backend service timeout (set to 1 hour). During a rolling update, a pod receives SIGTERM, sends its clients `Reconnect`, and Orleans moves its grains to live pods. For the player it's a short reconnect without losing the match.
- **Idempotency:** a repeated command with the same `CorrelationId` is not applied twice.
- **Versioning:** `ProtocolVersion` in `Hello`; below the minimum, the server replies `UpdateRequired`. The minimum version lives in Remote Config and in the server config.
- **Android specifics:** on `OnApplicationPause(true)` the connection closes cleanly; on resume, reconnect + snapshot.

---

## 6. Server (.NET 10)

### 6.1 Durak.Domain — the Rules Engine

A pure library with no I/O. It's the easiest part to cover with tests and the one to show in a code review.

```csharp
public sealed class DurakGame
{
    public static DurakGame Create(IReadOnlyList<PlayerId> seats, IRandomSource rng);
    public static DurakGame Create(IReadOnlyList<PlayerId> seats, IReadOnlyList<Card> deck, IRandomSource rng);

    public CommandResult Execute(PlayerId player, GameCommand command);   // the events, or why the command was rejected
    public IReadOnlyList<GameCommand> GetAvailableActions(PlayerId player);
    public PlayerView GetViewFor(PlayerId player);   // projection with hidden information removed
}
```

- Modes: throw-in (podkidnoy) and transfer (perevodnoy), 2–6 players, 36-card deck, throw-in limit (6, or the defender's card count). `Create` takes a `GameRules` argument once the transfer mode gives it something to choose.
- An available action is the command itself: `GetAvailableActions` returns `GameCommand` values.
- Events carry only what every player may know; a drawn card appears as a count. A player's own cards come from `GetViewFor`.
- The second `Create` deals a given deck. Rule tests use it to set up a position; the server always deals a shuffled standard deck.
- The shuffle draws from `SeededRandomSource`, a SHA-256 counter stream over a 32-byte seed: the deck order cannot be worked out from the cards a player has seen, and a seed deals the same game on any .NET version. The server takes the seed from the system's cryptographic RNG and stores it with the match for replays and dispute review.
- The state is immutable or cheaply copyable, which suits tests, bots (simulations) and replays.

### 6.2 Durak.Bots — AI

- `EasyBot` — heuristic: attack and defend with the lowest card that does the job, save trumps. It is a stateless function of a `PlayerView` and the available actions, so a bot knows only what a player in that seat knows.
- `HardBot` — **ISMCTS** (Information Set Monte Carlo Tree Search): samples possible deals of the hidden cards and simulates games on `Durak.Domain`.
- A bot takes the seat of a player who left and fills the lobby when matchmaking waits longer than X seconds (and is labelled as a bot).

### 6.3 Grains

| Grain | Key | Responsibility |
|---|---|---|
| `PlayerGrain` | `PlayerId` | Online session, connection observer, current match, presence, chat rate limit |
| `MatchmakerGrain` | `Mode:Players` | Rating-based queue whose window widens over time, bot fill |
| `MatchGrain` | `MatchId` | A `DurakGame` instance, turn timers, per-player projections, result persistence |
| `TournamentGrain` | `TournamentId` | Tournament lifecycle (reminders for start/end), registration, scores, prizes |
| `LeaderboardGrain` | `BoardId` | Facade over a Redis sorted set |
| `ChatRoomGrain` | `ChannelId` | Subscribers, history (last N in Redis), moderation |

Orleans on GCP:

- **Clustering, grain state, reminders:** ADO.NET providers on the same Cloud SQL (PostgreSQL). No separate store is needed.
- **Kubernetes hosting:** `Microsoft.Orleans.Hosting.Kubernetes` (`UseKubernetesHosting()`): a silo takes its name and address from its pod, and the cluster drops dead pods from membership faster.
- **Locally:** `UseLocalhostClustering()` and in-memory storage.

### 6.4 REST API (Minimal API)

```
GET  /v1/profile               # ETag = profile version
GET  /v1/progress              # level, XP, season, quests
POST /v1/rewards/{id}/claim    # Idempotency-Key header
GET  /v1/inventory
POST /v1/shop/purchase         # soft currency; Idempotency-Key
GET  /v1/tournaments?status=upcoming|active|finished
POST /v1/tournaments/{id}/join
GET  /v1/leaderboards/{id}?around=me
GET  /v1/matches/history
GET  /v1/matches/{id}/replay   # event log for the replay viewer
GET  /v1/config                # server-side live-ops config
```

Authentication is the standard `JwtBearer` with `Authority = https://securetoken.google.com/<project-id>` and `Audience = <project-id>`, with no password store of our own. Admin endpoints for the LiveOps console sit behind a separate policy: only the Cloud Run service account may call them.

---

## 7. Player Progress and Data Sync

### 7.1 Who Owns the Data

| Data | Owner | How it changes |
|---|---|---|
| Coins, XP, rating, stats, rewards, inventory | **Server** | Only as a result of server events (`MatchEnded`, `TournamentFinished`, `Purchase`). The client can't write them |
| Nickname, avatar | Server (validated) | `PATCH` + moderation |
| Settings (music and effects volume, vibration, performance mode) | **Client** | Kept on the device only (`PlayerPrefs`, §4.9) and never sent to the server: they describe the device, not the player |
| Profile cache on the device | Client | Cache only: shown at start, then replaced by the server's answer |

### 7.2 Data Model (Cloud SQL for PostgreSQL)

```
players(id, firebase_uid, nickname, avatar_id, created_at, version)
wallets(player_id, coins, version)
player_stats(player_id, games, wins, durak_count, rating, rating_deviation)
inventory_items(player_id, item_id, acquired_at, source)
matches(id, mode, started_at, ended_at, seed, result_json)
match_commands(match_id, seq, player_id, command, correlation_id, turn_deadline)  -- UNIQUE(match_id, seq); ADR 0005
match_participants(match_id, player_id, place, rating_delta)
reward_grants(id, player_id, source_type, source_id, payload, granted_at)  -- UNIQUE(source_type, source_id, player_id)
tournaments(id, type, starts_at, ends_at, config_json, status)
tournament_entries(tournament_id, player_id, score, games_played)
```

The `UNIQUE` constraint on `reward_grants` guarantees that a match or tournament reward is never granted twice, even on a retry.

### 7.3 "Match Ended" Flow

1. `MatchGrain` writes the result to `matches` and `match_participants` in one transaction.
2. It calls `PlayerGrain.ApplyMatchResult(matchId, ...)` for each participant. Inside: an insert into `reward_grants` plus wallet, rating and stats updates, in one transaction. A repeat is a no-op.
3. `PlayerGrain` sends the client `ProfileChanged(version)` and, if the player is in a tournament, notifies `TournamentGrain`.
4. A `match_ended` event is published to Pub/Sub (for analytics; it doesn't affect game logic).
5. The client updates `ProfileModel`, and the UI reacts through reactive properties.

Rating uses Glicko-2, a natural choice for a skill game.

---

## 8. Live Ops

### 8.1 Tournaments

| Format | Description | Complexity |
|---|---|---|
| **Arena** (MVP) | A 30–60 minute window, play as many games as you like, points per win plus a streak bonus; live leaderboard | Low: reuses matchmaking |
| **Knockout** | An 8/16-player bracket, rounds on a schedule | Medium: round sync, no-shows |
| **Daily / Weekly** | Recurring Arenas on a schedule from config | Config + reminders |

Lifecycle: `Scheduled → RegistrationOpen → Running → Finalizing → Finished`. Ten minutes before the start, registered players get an FCM push. Each tournament has its own chat channel. Prizes go through the same idempotent `reward_grants`.

### 8.2 Social: Chat

| Channel | Notes |
|---|---|
| Global (per language) | Slow mode, profanity filter |
| Tournament | Exists while the tournament runs |
| Match | Quick phrases and emotes only — the standard anti-toxicity choice for mobile card games |
| Friends / DM (stretch) | Persistent history in PostgreSQL |

Moderation: rate limit in `PlayerGrain`, word filter, `Report`, mute or ban from the LiveOps console. History: the last 100 messages per channel in a Redis list.

### 8.3 Events and Config

- **Remote Config (Firebase):** client flags, `min_client_version`, texts, the active theme id. A/B tests through Firebase A/B Testing on top of Remote Config.
- **Server config:** reward balance, tournament schedule, matchmaking parameters. Stored in the database, edited in the LiveOps console, applied without a restart (`IOptionsMonitor` / config change event).
- **Content:** the event theme ships in the APK in the Addressables `Events` group and is switched on by a Remote Config flag.

### 8.4 Analytics

```
Firebase Analytics (client) ──export──► BigQuery: analytics_<id>.events_*
Durak.Server ──► Pub/Sub topic game-events ──BigQuery subscription──► BigQuery: game.events
                                                                     │
                                                       Looker Studio dashboard
```

- Server events: `match_started`, `match_ended`, `turn_timeout`, `reconnect`, `tournament_joined`, `reward_granted`.
- Client and server events join on `firebase_uid`, e.g. "how many players never come back after their first loss".
- A Looker Studio dashboard (free), with a screenshot in the README: DAU, matches per hour, average game length, reconnect rate, tournament participation.

### 8.5 LiveOps Console (stretch goal)

A small Blazor app on **Cloud Run** behind **Identity-Aware Proxy**: create a tournament, send a push, see who's online and which matches are running, mute a player, open a match replay.

---

## 9. GCP Infrastructure

### 9.1 Why GKE Autopilot, Not Cloud Run

Cloud Run supports WebSockets, but Cloud Run instances **can't talk to each other directly**, while silos in an Orleans cluster communicate over TCP. Therefore:

| Service | Where | Why |
|---|---|---|
| `Durak.Server` (REST + WS + Orleans) | **GKE Autopilot** | Stateful cluster, pod-to-pod traffic, long-lived WebSockets, control over graceful shutdown |
| `LiveOps.Admin` | **Cloud Run** | Stateless, rare requests, scale to zero, IAP out of the box |

This comparison goes into ADR `0003-gke-vs-cloud-run.md`, which is not written yet.

### 9.2 Resources

| Resource | Purpose | Cost notes |
|---|---|---|
| GKE Autopilot | `Durak.Server` (2+ pods, HPA on CPU and connection count, PodDisruptionBudget) | The cluster management fee is covered by the GKE free tier (one Autopilot or zonal cluster per billing account); you pay for pod requests |
| External Application LB (Gateway API) | TLS, routing for `/v1/*` and `/ws` | `GCPBackendPolicy.timeoutSec: 3600` — **otherwise WebSockets drop after 30 s** |
| Artifact Registry | Docker images | Negligible |
| Cloud SQL for PostgreSQL | Players, matches, tournaments + Orleans (membership, state, reminders) | `db-f1-micro` / `db-g1-small` for a portfolio; connection through the Cloud SQL Auth Proxy sidecar + IAM auth |
| Memorystore for Redis | Leaderboards, chat history | ~$35/month for the smallest instance. For a portfolio, Redis can run in the cluster (StatefulSet), with Memorystore in Terraform behind a flag |
| Cloud Storage | Match replays | Negligible |
| Pub/Sub + BigQuery | Game events → analytics | Within the free tier at portfolio volumes |
| Secret Manager | The few secrets that remain | Most access goes through IAM, with no secrets |
| Cloud Logging / Trace / Monitoring | Logs, traces, metrics | The free tier covers portfolio volumes |
| Firebase | Auth, Crashlytics, Analytics, Remote Config, FCM | Spark/Blaze plan; free at portfolio volumes |

**Keyless identity.** `Durak.Server` pods run under a Kubernetes service account bound to a GCP service account through **Workload Identity Federation for GKE**. Access to Cloud SQL, Pub/Sub, Cloud Storage and the Firebase Admin SDK (Application Default Credentials) goes through it. There are no JSON keys anywhere, CI included.

The $300 GCP sign-up credit covers the start. After a demo, the cluster can scale down to one pod and Cloud SQL can be stopped when unused.

**Local development:** `docker compose up` (postgres, redis, Firebase Auth emulator, Pub/Sub emulator) → `dotnet run` → an Android device over USB + `adb reverse tcp:5000 tcp:5000` → the client connects to `ws://localhost:5000/ws`.

---

## 10. Testing

| Level | What | Tools |
|---|---|---|
| Domain unit | Every Durak rule and edge case (transfer, throw-in limit, empty deck, draw) | xUnit, **FsCheck** (properties: "36 cards are always in play", "a defender can't beat with a lower card") |
| Grains | A whole match, timeouts, reconnect, idempotent rewards | Orleans `TestCluster` |
| Integration | REST + WebSocket end to end, migrations | `WebApplicationFactory`, Testcontainers (PostgreSQL, Redis, Pub/Sub emulator) |
| Contract | Serialization matches on client and server | MessagePack round-trip tests in both projects |
| Client DI | Each scope's registrations live in an installer extension method (`InstallRoot`, `InstallMainMenu`), which an EditMode test builds into a plain `ContainerBuilder` and resolves its entry points, so a missing registration is caught before the game runs | VContainer `ContainerBuilder` in a test |
| Client EditMode | Presenters, `MatchEventApplier`, `RealtimeClient` (reconnect, seq/ack) with a fake transport | Unity Test Framework, NSubstitute |
| Client PlayMode | Smoke: Bootstrap → MainMenu → a match against a bot on a local server | Unity Test Framework |
| Load | 1000 concurrent bot clients against GKE, p95 turn latency, behaviour during a rolling update | **NBomber** (`tools/Durak.LoadTest`) |

The load test result (chart + configuration) goes in the README, along with proof that a rolling update under load doesn't lose a single match.

---

## 11. CI/CD and Releases

**`server.yml`** (GitHub Actions):
`dotnet build` → `dotnet test` (+ coverage: a summary on the run page, the HTML report as an artifact) → GCP auth via `google-github-actions/auth` with **Workload Identity Federation** (no keys) → Docker build → push to Artifact Registry → `terraform plan` (on PRs) / `apply` (on main) → `helm upgrade` to GKE → smoke test on `/health`.

**`client.yml`**:
GameCI `unity-test-runner` (EditMode + PlayMode) → `unity-builder` (Android, IL2CPP, ARM64) → APK (the Addressables content build runs as part of the player build) as an artifact and in **GitHub Releases** on a `v*` tag.

**Release management (even for an APK):**
- SemVer, `CHANGELOG.md`, tags.
- `ProtocolVersion` and `min_client_version`, with a demonstrable force-update scenario.
- Feature flags for unfinished features (trunk-based).
- `dev` and `prod` environments: separate GCP/Firebase projects (`durak-dev`, `durak-prod`), one Terraform module with different `tfvars`; the client build takes the server address and `google-services.json` from its build profile.
- APK signing with a keystore from GitHub Secrets.
- Promotion `dev → prod` with GitHub Environments and a manual approval (Cloud Deploy is an alternative).

---

## 12. Security and Anti-Cheat

- `wss://` and `https://` only (Google-managed TLS certificate on the load balancer).
- The server validates every command: whose turn, card in hand, does it beat.
- Hidden information never leaves the server.
- Cryptographic RNG for the shuffle, seed in the match log.
- Rate limiting (`Microsoft.AspNetCore.RateLimiting`) on REST and on WebSocket messages; Cloud Armor in front of the load balancer is optional.
- No secrets in the APK (`google-services.json` is not a secret). Server access goes through Workload Identity; the LiveOps console sits behind IAP.
- Firebase App Check (Play Integrity) is optional: it confirms requests come from the genuine APK.

---

## 13. Observability

- **OpenTelemetry** on the server: a trace from `Hello` to `MatchEnded`, Orleans metrics, ASP.NET metrics → OTLP → Cloud Trace and Cloud Monitoring; structured JSON logs → Cloud Logging with `trace_id`.
- Correlation: the Envelope's `CorrelationId` flows into the logs, and the client sends it to Crashlytics as a custom key.
- A Cloud Monitoring dashboard: players online, active matches, average queue time, reconnect rate, command validation errors (a sign of a client bug or a cheating attempt). An alerting policy on rising errors.

---

## 14. Roadmap

| Milestone | Outcome | Demonstrates |
|---|---|---|
| **M0. Foundations** | Monorepo, `Durak.Contracts` as a UPM package, CI for both sides, ADRs 0001–0003 | Architecture, CI |
| **M1. Domain + Bots** | Rules engine with tests, EasyBot, a console bot-vs-bot runner that replays a game from its seed, test coverage in server CI | Pure C#, testing, AI |
| **M2. Realtime match** | 1v1 over WebSocket locally: single-silo Orleans, MVP client, animations, reconnect | **Server-side game logic** |
| **M3. Accounts & Progress** | Firebase Auth, profile, wallet, rating, rewards, PostgreSQL | Progress sync, **Firebase** |
| **M4. Cloud** | Terraform, GKE Autopilot, Cloud SQL, Gateway, Workload Identity, OpenTelemetry | **GCP**, DevOps |
| **M5. Social** | Chat, presence, quick phrases, moderation | Social features |
| **M6. Live ops** | Arena tournaments, leaderboards, FCM push, Remote Config, a themed event (Addressables content in the APK, switched on by Remote Config), Pub/Sub → BigQuery, LiveOps console | **Live operations** |
| **M7. Polish & Showcase** | 2–6 players, transfer mode, HardBot (ISMCTS), replay viewer, load test, README, a 60–90 s video | UI/UX, tools, performance |

---

## 15. README Checklist

1. A gameplay GIF or video (15 s) at the top.
2. One sentence: *"Server-authoritative multiplayer Durak: thin Unity client, .NET/Orleans backend on GKE, Firebase, live-ops tournaments & chat."*
3. The architecture diagram (the mermaid chart from §2).
4. Links to `PROTOCOL.md`, the ADRs (especially "GKE vs Cloud Run" and "Postgres vs Firestore"), load test results, an analytics dashboard screenshot, CI and coverage badges.
5. **"How I used AI"**: which tasks went to an AI assistant, how its output was reviewed (`AGENTS.md`, the code-review agent), and which tests guard it.
6. "What I'd do next at scale": sharded matchmaking, a separate chat service, multi-region, anti-fraud.
7. A link to the APK in Releases.
