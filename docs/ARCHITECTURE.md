# Durak Online — Architecture

> A multiplayer Durak card game for Android (APK): a thin Unity client, a server-authoritative .NET backend, Google Cloud and Firebase infrastructure.
> The project shows a production approach to a client-server mobile game: server-side game logic, a realtime protocol,
> player progress sync, live ops (a table catalog and a schedule of events on the server), tests and CI/CD.

**Status.** This document is the target design: it describes how the finished project works, not only what exists today.

- **Client, built:** the Bootstrap scene with the Root and MainMenu scopes, scene flow, initialization steps, the loading screen, `IScopeLifetime`, Addressables with Content Directory groups, the uGUI layer of §4.9 (widgets, windows, settings, audio, theme), the main menu shell with the server's profile, its copy on the device and the window that changes the name and avatar, Firebase Auth and Crashlytics started at launch with an anonymous sign-in (checked on a device), the realtime connection with its state in the menu, the server's tables in the main menu with the opponent search at the chosen one and the reason when the server refuses it, the Events tab with the running events and the time they have left, the Shop tab with its shelves, the preview of a look and the payments of the test store, the chosen card back and felt in the menu and at the table, the Gameplay scope with a playable match against a player or a bot (table, hand, turn timer, result, match menu, reconnect and return at launch, card flights, sounds), the tutorial of the first match (§4.9), the cheats in a window of the Editor and in one of the main menu (§7.8), and EditMode tests for all of it, run by `.github/workflows/client.yml`.
- **Server, built:** the solution skeleton and its CI (`.github/workflows/server.yml`: build, test, a coverage summary and the deploy to Cloud Run from `main`). `Durak.Server` answers `/health`; on `/ws` it verifies the Firebase ID token in `Hello`, creates the player at their first sign-in, sends them their profile, keeps one connection per player, answers `Ping`, checks that the table a `QueueJoin` names is open and within the player's rating and coins, seats two players who chose the same table, or one player against `EasyBot` when nobody else comes or when they play the tutorial (§6.5), and deals once they are at the table. `GET /v1/tables` returns the open tables and the running events, and `PUT /v1/profile` changes the player's name and avatar. `GET /v1/shop` returns the open offers and the player's looks, and three more endpoints sell a look, take a payment and put an owned look to use. The development settings add `POST /v1/cheats` (§7.8). `Durak.Domain` holds the rules engine (throw-in with the transfer) and the seeded random source, `Durak.Bots` holds `EasyBot`, both with tests. `tools/Durak.BotRunner` plays two bots against each other in the console. `Durak.Matches` holds the match host with bot seats, turn timers and a bot for an absent player, the registry of running matches and a matchmaker with a queue per table. `Durak.Persistence` holds the table catalog (§7.4), the schedule of events (§8.2), the offers of the shop with its purchases and payments (§7.6, §7.7) and the players with their wallet and rating in PostgreSQL. It charges the entry at the deal, records the result of a match once with the Elo rating and the prize, returns the entry after a draw or a void match, and charges for a card taken back (§7.3). It also holds the command log: the header of every dealt match and each accepted command, written before it is applied. A player who signs in returns to their unfinished match, rebuilt from the log (ADR 0005).
- **Contracts, built:** `ProtocolVersion`, the realtime `Envelope`, `ProtocolSerializer`, `Hello`, `Welcome`, `ProfileChanged`, `MatchEnded`, `UpdateRequired` without `DownloadUrl`, `SessionReplaced`, `Ping` / `Pong`, `QueueJoin`, `QueueLeave`, `QueueRefused`, `Concede`, `MatchFound` without `Rules`, `TableReady`, the match commands (`Transfer` and `TakeBack` included) with `CommandReply`, `MatchSnapshot` / `MatchUpdate`, `SeatStatusChanged`, and of the REST API `TablesResponse`, `PublicProfile`, the types of the shop (§7.6) and `Cheat` (§7.8).
- **Not started:** `HardBot`, the other protocol messages, the other REST endpoints (§6.4), the daily reward (§7.5).
- **ADRs, written:** 0001, 0002 (superseded by 0006), 0003, 0005 and 0006 in `docs/adr/`.

The §3 tree marks paths that don't exist yet as *(planned)*, the scope table in §4.2 lists planned registrations separately, and the roadmap in §14 says what comes in which order.

---

## 0. TL;DR

| Layer | Technology |
|---|---|
| Client | Unity 6 (6000.7), C#, **VContainer**, **Addressables**, **UniTask**, **R3**, **MVP**, uGUI, LitMotion, Input System, Firebase SDK (Auth, Crashlytics, Analytics, Remote Config) |
| Contracts | `Durak.Contracts` — netstandard2.1, shared by client and server (UPM package), MessagePack |
| Server | .NET 10, ASP.NET Core (REST + WebSocket), **one process** that holds every running match in memory behind a per-match command queue, EF Core + PostgreSQL |
| Cloud | **Google Cloud**: Cloud Run (one instance that scales to zero), Cloud SQL for PostgreSQL, Artifact Registry, Secret Manager, Cloud Logging; set up by a `gcloud` script |
| Firebase | The same GCP project: Auth, Crashlytics, Analytics, Remote Config |
| CI/CD | GitHub Actions + Workload Identity Federation: `dotnet test` → image in Artifact Registry → deploy to Cloud Run; GameCI → Unity tests → APK in GitHub Releases |

Key principles:

1. **The server is authoritative.** The client sends only *intents* ("beat 7♥ with Q♥"); the server validates them, changes the state and broadcasts events.
2. **Thin client.** The client has no game rules. Along with the state, the server sends the list of available actions; the client only displays and animates.
3. **Hidden information stays on the server.** Each player receives only their own cards; opponents appear as card counts. There is nothing to cheat with.
4. **One realtime channel.** One WebSocket connection per client carries matchmaking, gameplay, presence and `ProfileChanged`. The player's profile comes over it too, because it changes when a match ends. REST covers everything that isn't realtime (the table catalog, the shop, the daily reward, match history).
5. **Firebase and GCP are one project.** Authentication, crash reports, analytics and server infrastructure live in a single Google Cloud project with shared IAM and no service-account keys in code.

Principles 1–3 are recorded in [ADR 0001](adr/0001-server-authoritative.md). The server's runtime is [ADR 0006](adr/0006-single-process-match-host.md), its hosting [ADR 0003](adr/0003-cloud-run.md), and how a running match survives a restart [ADR 0005](adr/0005-match-command-log.md).

---

## 1. Goals and What the Project Demonstrates

Durak is a skill game: the outcome depends on decisions, which makes it a good fit for rating, matchmaking and tables with stakes.

| Area | How the project shows it |
|---|---|
| Unity / C#, mobile | Android client on Unity 6; tuned for low-end devices, safe area, varied aspect ratios |
| Software architecture, design patterns | MVP, modular asmdefs that mirror DI scopes, app state machine, event-driven protocol; decisions recorded as ADRs in `docs/adr/` |
| Dependency injection | VContainer with Root / MainMenu / Gameplay scopes; presenters are plain C# classes with constructor injection |
| Testing, CI | xUnit and FsCheck on the server, Unity Test Framework on the client, GitHub Actions; CI and coverage badges in the README |
| **Server-side game logic** | The whole rules engine runs on the server; a match is one in-memory object whose commands run one at a time, and it survives a restart through its command log |
| **GCP** | Cloud Run, Cloud SQL, Artifact Registry, Secret Manager, Workload Identity Federation for CI; a cluster on GKE is the later scale-out step (§14) |
| **Firebase** | Auth (the server verifies ID tokens), Crashlytics, Analytics, Remote Config |
| Live ops, release management | A table catalog on the server, so stakes change without a client release; events scheduled ahead: timed tables and raised prizes; a shop whose offers are rows of the database; a daily reward; Remote Config, feature flags, protocol-version force update, semantic versions and a changelog |
| Game AI | Server-side Durak bots (lobby fill, replacing a player who left): heuristic → Monte Carlo over sampled deals |
| UI/UX, animation, audio, tools | Card animations, haptics, sound; an Editor tool that plays a recorded match, a debug console |
| AI-assisted development | A README section on how AI tools were used, how their output was reviewed, and which tests guard it (see `AGENTS.md` and the code-review agent) |

### 1.1 Why GCP

- Firebase is a GCP project. The server verifies Firebase ID tokens, and it can call the Firebase Admin SDK under its own service identity, with no JSON keys.
- Analytics can land in one place, BigQuery: Firebase Analytics exports there natively, and the server's events can follow (§8.4).
- One IAM model covers the game server, the database and Firebase.

### 1.2 Stack Decisions

- **R3 instead of UniRx.** UniRx is archived; R3 is its successor by the same author (Cysharp). `TimeProvider` and `FrameProvider` make timers and animations testable, the Observable Tracker catches leaked subscriptions, and it allocates less. Differences are listed in §4.4.
- **WebSocket, not SignalR.** Gameplay runs over a plain WebSocket with its own small protocol (a state version per match, a reply to every command, resync by snapshot; §5). The SignalR client is not supported on Unity and is fragile under IL2CPP, and a custom protocol shows more.
- **One process, not an actor cluster.** Every running match lives in the memory of one server process (§2, [ADR 0006](adr/0006-single-process-match-host.md)). Orleans is the candidate for the day one process is not enough.
- **PostgreSQL, not Firestore, for player data.** Firestore looks natural next to Firebase, but the economy is server-side: grants must happen in transactions with unique keys (idempotent rewards), and the client never writes to the database. This decision gets its own ADR (`0004-postgres-vs-firestore.md`).
- **No Redis.** One process has nothing to share with another.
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
        subgraph CR["Cloud Run service: one instance, scales to zero"]
            GW["Durak.Server<br/>ASP.NET Core: REST + /ws<br/>every running match in memory"]
        end
        SQL[(Cloud SQL<br/>PostgreSQL)]
        SM[Secret Manager]
        OBS[Cloud Logging]
        subgraph Firebase
            FA[Auth]
            FC[Crashlytics / Analytics]
            RC[Remote Config]
        end
    end

    RT -- "wss:// (MessagePack)" --> GW
    API -- "https:// (JSON)" --> GW
    FB --> FA & FC & RC
    GW -- "verify ID token" --> FA
    GW --> SQL & SM
    GW -. "structured logs" .-> OBS
```

### Why One Process

A Durak match is a **stateful** object: deck, hands, table, timers. The match must live in exactly one place, and its commands must run one at a time.

Inside one process both come almost for free:

- `MatchHost` — one object per match with a mailbox and a single loop that reads it. Commands, timer expiries and bot moves all arrive through the mailbox, so match code takes no locks.
- `MatchRegistry` finds a match by id and `PlayerConnections` finds a player's socket: two dictionary lookups.
- Timers come from `TimeProvider`, so a test plays a whole match, timeouts included, on `FakeTimeProvider`.

One process is enough for this game. A match is a few kilobytes and a few messages a minute, and the rules engine plays a whole game between two bots in well under a millisecond. What one process cannot do is survive its own stop, and that is covered by the command log ([ADR 0005](adr/0005-match-command-log.md)), which a cluster would have needed as well.

There is no Redis: one process has nothing to share with another.

The first design put each match in a Microsoft Orleans grain on a cluster in GKE ([ADR 0002](adr/0002-orleans.md)). It was replaced before any grain was written: a cluster answers a need the project does not have yet, and it rules out a host that scales to zero. The way back is kept short. The rest of the server reaches a match only by "post this to match X" and a player only by "send this to player Y", and with several processes those two become routed calls. The decision and its alternatives are in [ADR 0006](adr/0006-single-process-match-host.md), the hosting in [ADR 0003](adr/0003-cloud-run.md), and the scale-out step is on the roadmap (§14).

---

## 3. Repository Layout

```
durak/
├─ client/                          # Unity project
│  ├─ Assets/
│  │  ├─ _Project/
│  │  │  ├─ Scripts/                # one asmdef per folder
│  │  │  │  ├─ Core/                # IScopeLifetime, MVP base types, utilities
│  │  │  │  ├─ Infrastructure/      # Network (WS/REST), Firebase, Addressables, SceneFlow, Settings, Localization, Audio, Haptics, Input, Lifecycle, Performance
│  │  │  │  ├─ UI/                  # Shared uGUI: widgets, windows, SafeAreaFitter, UiTheme
│  │  │  │  ├─ Root/                # RootLifetimeScope, InitializationLogic, scene navigation, player data, the table catalog
│  │  │  │  ├─ MainMenu/            # MainMenuLifetimeScope: lobby, tables, matchmaking, profile
│  │  │  │  ├─ Gameplay/            # GameplayLifetimeScope: table, hand, card flights, match menu, result
│  │  │  │  ├─ Editor/              # Editor-only tools: the UI art generator (Durak/UI/Generate Art), the server choice (Durak/Server), the Android manifest and build callbacks, the recorded-match menu (Durak/Recorded Match), the cheats window (Durak/Cheats)
│  │  │  │  └─ Tests/EditMode/      # EditMode tests (PlayMode planned)
│  │  │  ├─ Addressables/           # (planned) Content directories shipped in the APK: tables, event themes
│  │  │  ├─ Art/AppIcon/            # Layers of the adaptive launcher icon
│  │  │  ├─ Art/Cards/              # The picture of every card, the card backs and the Cards sprite atlas
│  │  │  ├─ Art/Loading/            # Pictures of the loading screen: logo, deck, bar, coin; the shader of the glint on the name
│  │  │  ├─ Art/UI/                 # Generated sprites, felt gradients and icon PNGs, painted pictures (Paintings, and the large ones in Textures), the UI_Common sprite atlas, fonts
│  │  │  ├─ Configs/                # SceneCatalog (Addressable references to child scenes), ServerConfig (server addresses), UI/UiTheme, UI/CardFaces, UI/AvatarPictures, UI/EventLooks, UI/LookPictures, Localization (settings and the Texts table)
│  │  │  ├─ Prefabs/                # LoadingScreen overlay and its LoadingMessage; UI/Widgets: shared widget prefabs; UI/Windows: Window_Popup and its variants; UI/MainMenu: the table carousel and its page, the block of an event and its pictures, the cells of the shop and the pile of crystals; UI/Gameplay: the card and the card back
│  │  │  └─ Scenes/                 # Bootstrap (the only scene in Build Settings), MainMenu and Gameplay (Addressable)
│  │  ├─ Plugins/Android/           # Gradle templates patched by the External Dependency Manager
│  ├─ GooglePackages/               # Firebase SDK tarballs, in Git LFS (§4.4)
│  ├─ Packages/manifest.json        # "com.durak.contracts": "file:../../shared/Durak.Contracts"
│  └─ .gitignore                    # Unity ignore rules, anchored to client/
├─ shared/
│  └─ Durak.Contracts/              # UPM package: package.json + Runtime/ (asmdef + sources, C# 9)
│     └─ Runtime/                   # Envelope, ProtocolSerializer, ProtocolVersion, IsExternalInit polyfill
│        ├─ Messages/               # C2S / S2C messages
│        ├─ Match/                  # What match messages are made of: cards, the view, events, actions
│        ├─ Profile/                # What players see of each other: AvatarId, PublicProfile; the rules for a name; the looks of the shop
│        └─ Dto/                    # REST DTOs
├─ server/
│  ├─ Durak.slnx
│  ├─ Directory.Build.props         # net10.0, nullable, warnings as errors
│  ├─ Directory.Packages.props      # central package versions
│  ├─ src/
│  │  ├─ Durak.Contracts/           # csproj only: compiles shared/Durak.Contracts/Runtime/**/*.cs for netstandard2.1
│  │  ├─ Durak.Server/              # ASP.NET Core host: REST, /ws, player connections, composition
│  │  ├─ Durak.Domain/              # Rules engine: pure C#, no I/O
│  │  ├─ Durak.Bots/                # AI opponents
│  │  ├─ Durak.Matches/             # Match host, registry, matchmaker; no web types (§6.3)
│  │  ├─ Durak.Persistence/         # EF Core, migrations, the command log, the grant path
│  │  └─ Durak.LiveOps.Admin/       # (planned) Blazor console (stretch goal)
│  └─ tests/
│     ├─ Durak.Domain.Tests/        # xUnit, property-based (FsCheck)
│     ├─ Durak.Bots.Tests/          # xUnit, FsCheck: bots play whole games
│     ├─ Durak.Contracts.Tests/     # xUnit: the bytes of protocol messages, also pinned by the client tests
│     ├─ Durak.Matches.Tests/       # Whole matches in-process, without sockets
│     └─ Durak.Server.IntegrationTests/  # WebApplicationFactory and PostgreSQL in Testcontainers; needs Docker
├─ tools/
│  ├─ Durak.BotRunner/              # Console: bots play a game, replayed from its seed
│  ├─ Durak.LoadTest/               # (planned) NBomber: N bot clients over WebSocket
│  └─ unity-check.sh                # Compiles the client in the open Editor, prints the errors, runs EditMode tests on request
├─ infra/
│  ├─ setup-gcp.sh                  # gcloud setup script for the cloud resources; Terraform later (§9.2)
│  ├─ tables.sql                    # Edits the table catalog by hand (§7.4)
│  ├─ events.sql                    # Edits the schedule of events by hand (§8.2)
│  └─ offers.sql                    # Edits the offers of the shop by hand (§7.6)
├─ docs/
│  ├─ ARCHITECTURE.md
│  ├─ PROTOCOL.md                   # (planned)
│  └─ adr/                          # 0001-server-authoritative.md, 0002-orleans.md (superseded), 0003-cloud-run.md, 0005-match-command-log.md, 0006-single-process-match-host.md; (planned) 0004-postgres-vs-firestore.md
├─ AGENTS.md                        # Rules for AI agents and the code-review spec entry point
├─ global.json                      # pins the .NET SDK for every dotnet command in the repo
├─ docker-compose.yml               # PostgreSQL for local runs
└─ .github/workflows/
   ├─ server.yml                    # dotnet build + test; image and Cloud Run deploy from main (§11)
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
- Third-party references: every client assembly references `UniTask` and `R3.Unity`; the R3 core DLL is auto-referenced. `VContainer` starts at `Infrastructure`, so `Core` stays free of the container. `Infrastructure` references the Input System for the back button, and `Gameplay` to tell a touch Android took away from one the player ended; `Infrastructure`, `UI`, `MainMenu`, `Gameplay` and `Root` reference `LitMotion` (`UI`, `MainMenu` and `Gameplay` also `LitMotion.Extensions` for its uGUI bindings).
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
| **Root** | Whole app | Infrastructure: `ILogger` (Unity's `Debug.unityLogger`), `FrameProvider`, `TimeProvider`, `IMotionScheduler`, `IAppLifecycle`, `ISceneFlow` and `ISceneNavigation`, `InterruptedMatch`, `IAudioService` and `ISoundBank` (one `AudioService`, with the `SoundCatalog` and `IRandom`), `IMusicPlayer`, and the `IAudioClipLoader` and `IAudioClock` both use, `IHapticsService`, `ILoadingScreen` and `ILoadingMessage`, `IBackButton`, `FrameRatePolicy`. Network: `RealtimeClient` as `IConnectionStatusModel` and `IRealtimeClient`, with its `IRealtimeTransport` and `IIdTokenSource`; `ApiClient` as `IApiClient`; `Retries`; in the Editor a `RecordedMatchClient` can stand in for both clients (§4.6). Player data: `IProfileModel`, `IWalletModel`, `ProfileSync`, which fills both, with its `IProfileStore`, `SignedInPlayer`, which keeps the player's id from `Welcome`, `CheatService` (§7.8) with its `IGuestAccount`, `TutorialModel`, which knows whether the tutorial is offered and whether it runs, `TableCatalog`, `ISettingsModel` and `ISettingsService` (one `SettingsService`), `ITexts` and `ILanguageService` (one `LocalizedTexts`). Planned: `IAppRestarter`, `IToastService`; Firebase: `IAuthService`, `IRemoteConfig`, `IAnalytics`, `ICrashReporter`, and `IPushService` if FCM is added (§4.8) |
| **MainMenu** | While the menu is open | `IAssetProvider` (every scene scope has its own), `IWindowService` with the settings, profile, cheats, return-to-match and look windows and the two of a payment, `MainMenuNavigation`, `HeaderPresenter`, `WalletPresenter`, `TabBarPresenter`, `ContentPresenter`, `HomePresenter`, `EventsPresenter`, `TableAccess`, which tells both whether a table can be played, `OpponentSearch` with its `SearchPresenter`, `TutorialInvitePresenter`, `ShopService` and `ShopPresenter` with the `LookSelection` that names the look its window shows, `PaymentService` with the `TestStore` as `IPaymentStore` (§7.7), `FeltPresenter`; planned: `RewardsPopupPresenter`, the daily reward window (§7.5) |
| **Gameplay** | While the table is open, for one match or several in a row | `IAssetProvider`, `IWindowService` with the match menu and leave-match windows, `TableExit`, `MatchService` as `IMatchModel` and `IMatchService`, `MatchPlayback`, `CardPlay`, `MatchSounds`, `MatchText`, `OpponentPresenter`, `DeckPresenter`, `TablePresenter`, `HandPresenter`, `ActionBarPresenter`, `TurnTimerPresenter`, `ResultPresenter`, `NextMatchSearchPresenter`, `TutorialGuide` with its `TutorialPresenter`, `ConnectionOverlayPresenter`, `CardBackPresenter`, `FeltPresenter` |

Rule: **register in the narrowest scope a service can live in.** Root gets only what both children need or what must survive a scene switch. Example: the WebSocket connection must not drop when moving from the lobby into a match, so `IRealtimeClient` lives in Root.

#### How a Scope Is Created and Destroyed

1. **Bootstrap.** The `Bootstrap` scene is the only scene in Build Settings and is never unloaded. It holds one GameObject, `RootLifetimeScope`, and its serialized fields say how the game loads: the `SceneCatalog` (Addressable references to the child scenes), the `SoundCatalog`, the `ServerConfig` (server addresses) and the loading screen prefab. Everything else is created from code. A child scene builds nothing on its own, so in the Editor `PlayFromBootstrap` (`Durak.Client.Editor`) sets `EditorSceneManager.playModeStartScene` to Bootstrap: Play starts the whole app whichever scene is open.
2. **Initialization.** Root's entry point, `InitializationLogic` (`IAsyncStartable`), shows the loading screen, runs every registered `IInitializationStep` in registration order (Firebase first, so that Crashlytics covers the steps after it, then the realtime connection, Addressables, the TextMeshPro assets, the texts, the UI sounds and the wait for the server), waits until the pictures of the loading screen are in, calls `ISceneFlow.GoToMainMenu` and hides the screen. A failed step is logged and stops the sequence. A step whose work the game can do without catches its own failure instead: `UiSoundsStep` logs it and the app starts silent, and `FirebaseStep` logs it and the connection keeps retrying. The connection step only starts the connection, so a server that has to wake up does it while the content loads. `FirstConnectionStep`, the last one, waits until the first attempt to connect ends and says so on the loading screen: the menu offers nothing to do without the server. If that attempt fails, the menu opens all the same, names the reason in the place of the Play button, and the connection keeps retrying behind it. Cancellation of Root's own token, which happens when Root is destroyed, is not logged. An `OperationCanceledException` from a step's own timeout is a failure and is logged.
3. **Child scope.** `SceneFlow` loads the child scene additively through Addressables and makes it the active scene. The scene's root GameObject carries a `SceneLifetimeScope` subclass, which never builds itself on `Awake` because `autoRun` is forced off. `SceneFlow` then calls `Build()` inside `LifetimeScope.EnqueueParent(root)`. The parent is set for one synchronous call, not for the whole asynchronous load, and the order is explicit: scene loaded, scope built, entry points started.
4. When the scene unloads, its `LifetimeScope` is destroyed and disposes its container. Every `IDisposable` it created is disposed, and `IScopeLifetime` cancels its token, ending the scope's R3 subscriptions and UniTask operations.
5. After unloading, `Resources.UnloadUnusedAssets()` runs. Addressables handles loaded in the scope are released by its own `ScopedAssetProvider`.

```csharp
public sealed class RootLifetimeScope : LifetimeScope
{
    [SerializeField] private SceneCatalog _scenes;
    [SerializeField] private SoundCatalog _sounds;
    [SerializeField] private ServerConfig _server;
    [SerializeField] private LoadingScreen _loadingScreen;

    protected override void Configure(IContainerBuilder builder) =>
        builder.InstallRoot(this, _scenes, _sounds, _server, _loadingScreen);
}

public static class RootInstaller
{
    // Excerpt: RootInstaller.cs has the full list.
    public static void InstallRoot(this IContainerBuilder builder, LifetimeScope root, SceneCatalog scenes, SoundCatalog sounds, ServerConfig server, LoadingScreen loadingScreen)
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

        builder.Register<FirebaseStep>(Lifetime.Singleton).As<IInitializationStep>();
        builder.Register<RealtimeClient>(Lifetime.Singleton).As<IInitializationStep, IConnectionStatusModel, IRealtimeClient>();
        builder.Register<AddressablesInitializationStep>(Lifetime.Singleton).As<IInitializationStep>();
        builder.Register<TextMeshProAssetsStep>(Lifetime.Singleton).As<IInitializationStep>();
        builder.Register<LocalizedTexts>(Lifetime.Singleton).As<IInitializationStep, ITexts, ILanguageService>();
        builder.Register<UiSoundsStep>(Lifetime.Singleton).As<IInitializationStep>();
        builder.Register<FirstConnectionStep>(Lifetime.Singleton).As<IInitializationStep>();

        builder.RegisterInstance(UnityFrameProvider.Update);
        builder.RegisterInstance(MotionScheduler.UpdateIgnoreTimeScale);
        builder.RegisterComponentOnNewGameObject<AppLifecycle>(Lifetime.Singleton).UnderTransform(root.transform).As<IAppLifecycle>();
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

    public UniTask GoToGameplay(IProgress<float> progress, CancellationToken cancellation) =>
        Switch(_scenes.Gameplay, progress, cancellation);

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

The Gameplay scope follows the same pattern:

```csharp
public sealed class GameplayLifetimeScope : SceneLifetimeScope
{
    [SerializeField] private TableView _table;
    [SerializeField] private HandView _hand;
    // ... and the other views of the scene

    protected override void ConfigureScene(IContainerBuilder builder) =>
        builder.InstallGameplay(_table, _hand, ...);
}

// GameplayInstaller.InstallGameplay
builder.RegisterEntryPoint<MatchService>();
builder.RegisterEntryPoint<MatchPlayback>().AsSelf();
builder.RegisterEntryPoint<CardPlay>().AsSelf();
builder.RegisterViewPresenter<ITableView, TableView, TablePresenter>(table);
builder.RegisterViewPresenter<IHandView, HandView, HandPresenter>(hand);
```

A child scope never calls `ISceneFlow` itself, because the switch destroys that scope before it ends. It asks `ISceneNavigation` in Root, which runs the switch under the loading screen on Root's lifetime. The main menu always opens under the whole screen. The table opens under its shade alone, unless the whole screen is already up, as in a launch. A scene may ask to leave while it is still opening; the navigation then goes on to the last destination asked for. The first main menu of a launch goes through it too, so a running match named during the launch opens right after that menu.

`Lifetime.Singleton` in a child scope means "one instance per this scope": a new table gets a new `MatchService`.

As networking and player data arrive, each registers through an extension method on `IContainerBuilder` (`InstallNetworking()`), one per feature, which keeps `Configure` short. Their startup work becomes `IInitializationStep`s.

**Why scope building is manual.** The Zenject habit is to let each scene's context build itself and to point it at its parent with a static "next parent" that stays set while the scene loads. VContainer supports that (`EnqueueParent` around `LoadSceneAsync`), but the static stays set across frames, and anything else that builds during the load would pick it up. Building by hand after the load keeps the static override to one synchronous call. It also makes the order testable: the scene and its views exist before any constructor runs.

#### Loading Screen

The loading screen is an overlay owned by Root, not a scene. `RootLifetimeScope` instantiates the prefab under itself, so the overlay lives in the Bootstrap scene and goes away with it on a soft restart. `ILoadingScreen` is `ShowLaunchAsync()`, `Show()`, `DarkenAsync()`, `Hide()` and `IProgress<float>`; `ILoadingMessage`, on the same component, puts one line of text above the bar. It covers startup and every scene switch, appears in the same frame because nothing has to load, and sits above every scene's UI: an overlay Canvas with sort order 1000 and a `GraphicRaycaster` that swallows input. Each initialization step counts as one stage of equal weight, and the scene load is the last stage. `ProgressRange` maps the scene's 0–1 onto that stage. `Hide()` returns at once and the overlay fades out by itself, through black, so nobody awaits it and a `Show()` during the fade simply takes over; in performance mode it disappears at once. `DarkenAsync()` is the cover for a switch that should not look like loading: only the shade fades in, without the logo and the bar, and the navigation awaits it, because the scene under it is unloaded as soon as the switch starts. The table opens that way, since its scene ships in the APK and loads in a moment. Its pictures are sprites of its own (`Art/Loading`), and the logo has the name drawn in, because the overlay can use neither the `UI_Common` atlas (§4.7) nor TextMeshPro (§4.9). The line of text is therefore a prefab in the `Boot` group, put into the overlay on demand, and only a step after the TextMeshPro assets and the texts may ask for it. The table behind them is the menu's: the green felt, the cloth and the wood frame from `Art/UI/Textures`. They are in no atlas, so the overlay refers to them directly, and the player carries a second copy of the three, under 1 MB. The felt is always green, whatever the player chose: the other felts are Addressables (`Cosmetics`, §4.7), and the overlay cannot wait for a load.

At launch the pictures come in one after another (`ShowLaunchAsync()`, `LoadingPictures`): the hat, the name and the deck grow into place from top to bottom, then a glint runs over the name. A launch that is ready earlier waits for the end of it, before the menu's scene loads, so that the menu's own opening is not played under the cover. A switch to the menu is usually over before the first picture would be in, so `Show()` has them in place at once, and so has a launch in performance mode. The hat and the name are two sprites of one texture, `logo.png`. The glint is a shader on the name (`logo_glint`), because a mask would light the shadow drawn around the letters as well.

A separate loading scene was rejected. It has to load before it can show anything, it adds a load and an unload to every switch, and it needs camera and Canvas sorting coordinated across three scenes.

Bootstrap has no camera and no EventSystem. Its `RootLifetimeScope` object holds the only AudioListener, so the music goes on while scenes switch; a camera in a child scene has none. Each child scene brings its own Main Camera and EventSystem, and only one child scene is loaded at a time.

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
- A Root singleton never holds references to child-scope objects and never takes callbacks from them. The other direction is fine: a menu presenter subscribes to `IProfileModel` in Root and puts the subscription into its own `IScopeLifetime`.
- SDK wrappers with static events (Firebase Auth `StateChanged`; FCM `MessageReceived` if push is added) unsubscribe in `Dispose`. Otherwise, after a soft restart (below), handlers fire twice.
- The R3 Observable Tracker (an Editor window) shows live subscriptions. After Gameplay unloads, no match subscription should remain — a convenient leak check.

#### Passing Data Between Scopes

MainMenu and Gameplay can't see each other, and they hand each other nothing: each scope asks the server for what it needs.

- **MainMenu → Gameplay:** the first opponent is found in the menu. `OpponentSearch` (MainMenu scope) sends `QueueJoin` with the chosen table, shows the search panel over the menu and, on `MatchFound`, shows the opponent for a moment and opens the table. It hands the table nothing: `MatchService` in the Gameplay scope sends `QueueJoin` without a table, which returns the player to the match the server already holds, and answers `MatchFound` with `TableReady`. The server deals only then (§5.3), so the scene switch costs the player of a new match no turn time and the deal is seen from its first card. A match that is already running, one the player left and searches into again, comes with its snapshot, and the table opens at once. A reconnect takes the same path. When no match is running any more, the server refuses the return and the table leads back to the menu. "Play again" searches at the table, for the table `MatchFound` named: `MatchService` shows its search as `NextMatchSearch` on the same panel (`SearchView`, in the UI assembly because both scenes use it), and holds `TableReady` back while the found opponent is shown, so that pause costs nobody turn time either; after it the panel closes and the table waits for the deal as it does on arrival from the menu. Closing the search panel, "Cancel" at the table and the match menu lead back to the main menu. Leaving before the deal sends `QueueLeave` as the player leaves, not when the table closes, so a deal that arrives in between does not keep the seat: it stops the search, or puts a bot on the seat at once.
- **A refused join:** `QueueRefused` ends the search in both scenes, and the search panel names the reason until the player closes it. In the menu that uncovers the tables; at the table, where there is no other table to choose, it leads to the main menu. A reconnect does not repeat a refused join. The answer is matched to the join by its `RequestId`, which `IRealtimeClient` issues for the whole session, so a late refusal of a cancelled search, or of the scene before, does not end the next search.
- **Leaving a match is losing it:** once a match is dealt, the match menu's way out goes through `TableExit`, which asks first. "Leave" sends `Concede`: the server ends the match with the leaver as the durak, and the opponent's result says that they left. A table that closes with the app or its connection sends nothing, so the seat is held as for a lost connection (§5.6).
- **Gameplay → MainMenu:** the match result is already on the server. `ProfileSync` in Root receives `ProfileChanged` and fills `IProfileModel` and `IWalletModel`, so the menu shows current data when it opens. What the match itself changed comes to the table in `MatchEnded`: `MatchService` keeps it as `IMatchModel.Reward`, unless the player has moved on to another match, and the result screen adds the coins and the rating without waiting for them. For a "you won 120 coins" popup, `MatchResult` goes into a Root service, `IPendingRewards`, which the menu reads on start.
- **Return at launch:** if the first `Welcome` after the launch names an active match, the app was closed during it. `InterruptedMatch` in Root keeps its id, and the main menu offers the choice in a window: return to the table, or leave the match, which sends `Concede` from the menu. The offer is made once, by the first main menu. A later `Welcome` never makes one, and one that no longer names the match withdraws it, as does the match's last update. "Leave match" needs a connection, and the window stays until the server ends the match, so a concession that did not arrive can be given again. A match still running is reached through Play. A tutorial is never offered back: the menu invites to it again, and Play starts it from its first card.
- **Tutorial:** both scenes need to know about it, so `TutorialModel` in Root listens for it. The menu asks whether to invite the player (`IsOffered`), the table whether to explain the match and keep its exits closed (`IsRunning`). It is known before the table opens, so no exit shows for a moment.

#### Why There Is No Savegame Scope

Offline games with a local save often put a Savegame scope between Root and the scenes. It holds the models bound to one save and is rebuilt when the save changes (picking a cloud save in a conflict, signing into another account) without touching the SDKs and infrastructure in Root.

Durak has no local save: the server is the source of truth and the client keeps only a cache. A Savegame scope isn't needed. The problem it solves remains, though: after an account switch, no model or subscription of the previous player may survive.

With three scopes this is solved by a **soft restart**. On sign-out, account switch or a `SessionReplaced` message (signed in from another device), `IAppRestarter` loads the `Bootstrap` scene with `LoadSceneMode.Single`. Unity unloads every scene, the Root scope is destroyed with the player models and the connection, and a fresh Root starts from a clean slate. After `SessionReplaced` the fresh Root waits for the player before it connects again (§5.6). Account switches are rare, so an extra 1–2 seconds of loading is acceptable.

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
| `MessageBroker` (UniRx) | No global bus: a service exposes `Observable<T>` and consumers inject it; server messages come from `IRealtimeClient.Received` |

For IL2CPP builds, the VContainer Source Generator can wire dependencies with generated code instead of reflection. It is not installed: the first device build showed that reflection-based injection survives IL2CPP at the project's managed stripping level (Minimal). A higher level reopens the question.

### 4.3 App Flow (State Machine)

```mermaid
stateDiagram-v2
    [*] --> Bootstrap
    Bootstrap --> MainMenu: Firebase init, Remote Config fetch, first attempt to connect
    MainMenu --> Gameplay: Play finds an opponent (needs a connection), or Welcome names an active match
    Gameplay --> Gameplay: QueueJoin → MatchFound → TableReady, also for Play again
    Gameplay --> MainMenu: result screen or match menu → exit
    MainMenu --> ForceUpdate: protocol version not supported
    Gameplay --> Reconnecting: connection lost
    Reconnecting --> Gameplay: the same match is running
    Reconnecting --> MainMenu: the match is gone
    MainMenu --> Bootstrap: account switch (soft restart)
```

`Bootstrap` runs in Root as the `IInitializationStep`s of `InitializationLogic`. `MainMenu` and `Gameplay` are separate child scopes. The first attempt to sign in and connect belongs to `Bootstrap` (§4.2). Later ones go on in Root behind the scenes: while there is no connection, the menu says why in the place of the Play button.

### 4.4 MVP

- **Model** — a read-only client-side projection of server state built on **R3**: `ReactiveProperty<T>` inside, `ReadOnlyReactiveProperty<T>` outside. Lists are `ReadOnlyReactiveProperty<IReadOnlyList<T>>`, replaced as a whole. The match model is one immutable `MatchState` (the per-player view, its version and the available actions), replaced as a whole with every server message by its only writer, `MatchService`.
- **View** — a "dumb" `MonoBehaviour`: UI references, animations, input as `Observable<T>`. It implements an interface (`IHandView`), so the presenter is testable without Unity.
- **Presenter** — plain C#, created by VContainer. It subscribes to the Model and the View, sends intents to `IMatchService`, and puts subscriptions into its scope's `IScopeLifetime`.
- A presenter that paints state implements `IInitializable`, not `IStartable`: VContainer runs `Initialize` inside `Build`, while `Start` waits for the next player-loop tick, so the first rendered frame would still show the prefab's sample text. `ReadOnlyReactiveProperty` emits its current value on subscribe, so subscribing in `Initialize` is enough to paint the start state.
- A pair registers in one line: `builder.RegisterViewPresenter<IHandView, HandView, HandPresenter>(_hand)` (`Durak.Client.Infrastructure.Mvp`), which wraps `RegisterComponent(view).As<TViewInterface>()` and `RegisterEntryPoint<TPresenter>()`.

```csharp
public interface IMatchModel
{
    ReadOnlyReactiveProperty<MatchState> State { get; }
}

public sealed class HandPresenter : IInitializable
{
    private readonly IHandView _view;
    private readonly IMatchModel _model;
    private readonly MatchPlayback _playback;
    private readonly CardPlay _play;
    private readonly IScopeLifetime _lifetime;

    // constructor injection

    public void Initialize()
    {
        _playback.Shown
            .CombineLatest(_model.State, _playback.ActionsOnceShown, _play.Selected, _model.CardsBeingPlayed, static (shown, latest, actions, selected, played) =>
                (Cards: Arrange(shown, latest, actions, selected, played), shown?.Motion))
            .Subscribe(_view, static (hand, view) => view.Show(hand.Cards, hand.Motion ?? MatchMotion.Appear))
            .AddTo(_lifetime);

        _view.CardDropped
            .Subscribe(_play, static (drop, play) => play.Drop(drop.Card, drop.OntoOrNull, drop.IsOverTable))
            .AddTo(_lifetime);

        // the same for a card tapped, picked up and put back
    }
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

**Installation.** Everything comes through the Unity Package Manager. Addressables (`com.unity.addressables`) comes from the Unity registry; `client/Packages/manifest.json` declares two scoped registries. OpenUPM (`package.openupm.com`) serves VContainer (`jp.hadashikick.vcontainer`), UniTask (`com.cysharp.unitask`), R3's Unity integration (`com.cysharp.r3`: `FrameProvider`, Observable Tracker, `AddTo(Component)`) and LitMotion (`com.annulusgames.lit-motion`), the tween library behind window and widget animations. The UnityNuGet registry (`unitynuget-registry.openupm.com`, scope `org.nuget`) serves NuGet packages as UPM packages: the R3 core (`org.nuget.r3`), MessagePack (`org.nuget.messagepack`, a dependency of the contracts package itself) and what they depend on. So far that means no NuGetForUnity and no DLLs committed under `Assets/`; versions are pinned in `packages-lock.json`. The Firebase SDK is the exception to the registries: Google publishes it only as tarballs, so `client/GooglePackages/` holds them in Git LFS and the manifest points at the files. All Firebase packages stay on one version. Their dependency, the External Dependency Manager, comes from OpenUPM. MessagePack-CSharp is on v4: v3 is in maintenance, and v4 has a formatter set meant for IL2CPP. Its documented Unity setup goes through NuGetForUnity, but the registry package works too and brings the source generator with it; a round trip under IL2CPP was checked on a device. The server and the contracts package pin the same version.

### 4.5 The Model Updates at Once, the Visuals in Sequence

A key detail of a thin client: server events arrive faster than animations play. `MatchPlayback` stands between the model and the table for that.

1. `MatchService` receives a `MatchUpdate` and publishes its `View` and `Events` immediately, so the model is always the server's latest state (§5.3).
2. One update can hold the last card of a bout, the cleared table and the draw, while its `View` shows only where that ends. `MatchFrames` rebuilds the steps between from the previous view and the events. The steps are for the eye only: the last frame of every update is the server's own state, so a mistake in a step cannot outlive the update.
3. `MatchPlayback` shows the frames one after another. A frame says how long the one before it stays on screen, so after a quiet moment a move is shown at once. A playback that falls far behind drops its frames and goes to the latest state.
4. The hand, the table, the opponent, the deck, the result and the action bar follow `MatchPlayback.Shown`. The turn timer and the connection panel follow the model, because the server's clock doesn't wait for the table.
5. What the player may do is `MatchPlayback.ActionsOnceShown`: the server's `AvailableActions`, offered once the table shows the state they belong to, so nobody answers a card that isn't there yet. It doesn't depend on whose turn it is, because in Durak a player throws in outside their own turn.
6. A card dropped on the table stays where the finger left it. It flies to its place when the server confirms the move, and goes back to the hand when the server declines it.
7. A `MatchSnapshot`, after a reconnect too, replaces whatever was still to be shown. Cards new to the screen appear in their places, and cards already on it slide to theirs. Only the first snapshot of a new match is dealt from the deck.

**Card flights.** `CardPool` has one view per face-up card for the hand and the table together. The hand and the table only say where their cards lie; the pool compares that with what is on screen once per frame, so a card that changes areas flies there and nobody has to describe the flight. A card new to the pool comes from the deck or the opponent, and one that no area holds any more goes to the discard pile or the opponent.

**Playing a card.** A swipe plays a card, a tap only shows what it can do: a slip of the finger must not make a move. A card with several plays needs a place that chooses between them: dropped onto a card it beats that card, dropped beside the cards it transfers the attack, and a flick that ends short of the table chooses nothing. While the server offers a transfer, the table keeps an empty place for it where the card will land, with the rank it takes, and lights it for a card that can go there; between that place and a card the closer one wins. `CardFingers` turns touches into what the player did with a card, and `CardPool` adds which table card it was dropped on. `CardPlay` turns that into one of the server's actions. `MatchService` knows which cards are being played (`IMatchModel.CardsBeingPlayed`), because it is the one that sends a stale play again (§5.5).

### 4.6 Client Networking

```
IRealtimeTransport   ← ClientWebSocket (System.Net.WebSockets, works under IL2CPP)
      ↑
RealtimeClient       ← Envelope, heartbeat, reconnect with exponential backoff + jitter,
                        one send loop, Received: Observable<Envelope>
      ↑
MatchService
```

- A message is sent only while there is a connection and is never queued for the next one: after a reconnect the state has moved on, and a command names the state it was made for. Consumers react to `Welcome` instead, which `Received` publishes like any other message.

- Serialization: **MessagePack-CSharp** (source generator, AOT-safe). Debug builds can switch to JSON to read the traffic.
- Every async API is `UniTask` with a `CancellationToken` tied to its scope.
- REST: `ApiClient`, `UnityWebRequest` + UniTask with `Authorization: Bearer <Firebase ID token>`, asks the server of the realtime connection: `ServerConfig` derives the address from the same entry. It sends a request once more only when the server refused the ID token, with a refreshed one; whoever owns the data decides about any other attempt. An `ApiRefusalException` says that another attempt won't help; a server that is only busy is a failure like a lost connection. Bodies are read into the records of `Durak.Contracts` (`Dto/`, `PublicProfile`) and written from them with Newtonsoft.Json (`com.unity.nuget.newtonsoft-json`), because `JsonUtility` fills neither a record nor an `int?`. Newtonsoft reaches their constructors and properties by reflection, so a `link.xml` keeps them from IL2CPP's code stripping, and a new DTO is proven by a build on a device.
- `Retries` (Root) holds the pause before another attempt: it grows with every failure and has jitter, so that the clients don't come back all at once. `RealtimeClient` waits by it between connections, and `TableCatalog`, `ShopService` and `PaymentService` repeat a request by it until the server has answered. What the player asked for with a button (a purchase, a look, a profile) is not repeated: the player presses again.
- The local server speaks plain HTTP, so `PlayerSettings.insecureHttpOption` is `DevelopmentOnly`. A release build refuses plain HTTP.
- `TableCatalog` (Root) owns the tables of the server (§7.4) and its running events (§8.2). It loads both on every connection, whenever the menu asks and, also during a match, when the first event ends, and repeats a failed load, whatever the failure, while the connection holds. It keeps the last tables for the session, so a menu opened after a match shows them at once and a reload changes them only when the server's answer differs.
- The client asks the Firebase SDK for a current ID token before every REST call and every connect instead of keeping one: a token lasts an hour. The same call signs a new player in anonymously, so a failed sign-in is retried like a failed connection.
- `JsonProfileStore` keeps the last profile in a JSON file on the device for an instant start; the server remains the source of truth. The copy is only shown: its version is not kept, so whatever profile the server sends first replaces it. After that `ProfileSync` drops a profile older than the last one received (§5.3).

**Recorded matches (Editor only).** `Durak/Recorded Match/Record Matches` adds a `MatchRecorder` to Root. It listens to `IRealtimeClient.Received` and writes the messages the table shows, each with the pause before it, to one file per match in `client/Recordings/`, which Git ignores. `Durak/Recorded Match/Play...` enters Play Mode with a `RecordedMatchClient` registered in place of `RealtimeClient` and `ApiClient`: no server, no sign-in and no tables in the menu. Its `Welcome` names the recorded match as still running, so the main menu offers a return to it (§4.2), and "Return" starts the playback. Everything above `IRealtimeClient` is the code a live match runs, which is the point of the tool: an animation or sound problem seen once can be watched again. The recording holds what the server sent to one seat, so the player's own moves are in it and moves sent during playback are ignored; leaving or conceding stops it.

### 4.7 Addressables

Every group uses the **Content Directory** schema, not the AssetBundle-based *Content Packing & Loading* schema. Content directories are Unity 6's newer content format: Addressables mounts a directory on first use (`ContentLoadManager.RegisterContentDirectory`) and keeps the mount until it shuts down. Assets and scenes load from it without the AssetBundle layer. The runtime path is compiled under `ENABLE_CONTENT_DIRECTORIES`.

Content directories don't support remote loading or a CDN, so **all content ships inside the APK**. The game doesn't need downloadable content yet: the asset set is small and a new APK is cheap for a sideloaded portfolio build. Addressables still earns its place: loading by address and label, reference counting, and per-scope release.

| Group | Contents |
|---|---|
| `Scenes` | Child scenes loaded by `SceneFlow`: `MainMenu` and `Gameplay`. The default group |
| `Boot` | `TMP Settings` (address `TMP Settings`) and every game font asset under `_Project` (address = asset name, label `tmp_font`), loaded before the menu, and the text of the loading screen (`LoadingMessage`). The loading screen itself is referenced directly by the Bootstrap scene, not loaded through Addressables |
| `Core` | The sprite atlases `UI_Common` and `Cards` (address = atlas name), window prefabs (address = prefab name: `Window_Settings`, `Window_MatchMenu`, `Window_LeaveMatch`, `Window_ReturnToMatch`, `Window_Profile`, `Window_Cheats`, `Window_Look`, `Window_TestPayment`, `Window_Payment`) and the sound effects of the UI and the match (address = clip name, `Sfx_Click`), loaded by GUID through the `SoundCatalog`; later the table |
| `Music` | Background music tracks (address = clip name: `Music_MainMenu`, `Music_Gameplay`), loaded by `MusicPlayer` one track at a time and released when the track stops |
| `Cosmetics` | The felts of the shop (§7.6; address = texture name), each loaded when it is first shown and released with the scene's scope. The card backs are in the `Cards` atlas, because a back is always drawn next to the cards |
| `Events` *(planned)* | Themed live-ops event content (label `event_<id>`) |

- The sound effects are explicit entries of `Core` because the `SoundCatalog` loads them by GUID through `AssetReference`s, and an `AssetReference` resolves only to an Addressable entry.
- The `UI_Common` sprite atlas is an explicit entry of `Core`, so the MainMenu scene (`Scenes`) and the window prefabs (`Core`) share one copy instead of each pulling it in as a dependency. `Cards` is one for the same reason: the menu's fan and the match both show cards. The loading screen, which is built into the player, must not use sprites of either atlas, or it would ship twice.
- A themed event ships in the APK ahead of time and stays hidden until Remote Config switches it on. Content for an event nobody planned needs a new APK.
- There is no catalog update on start and no download step.
- If downloadable content becomes necessary, it needs AssetBundle-based remote groups served from Cloud Storage behind Cloud CDN. That is a new decision and gets its own ADR. Code above `IAssetProvider` doesn't change: it loads by address or label either way.
- Assets are accessed only through `IAssetProvider`. Each scene scope registers its own `ScopedAssetProvider`, which keeps every handle it loads and releases them all when the scope is disposed; Addressables counts the references.
- Some Root services call Addressables directly, because what they load doesn't follow a scope's lifetime; all of them live in `Infrastructure`:
  - `AddressablesInitializationStep` initializes Addressables before anything loads.
  - `SceneFlow` loads each child scene and unloads it on the next switch, since the scene's own scope cannot release the scene it lives in.
  - `TextMeshProAssetsStep` loads the fonts and keeps them for the app's lifetime.
  - `LoadingScreen` creates its message and releases it when the message is hidden.
  - `AddressablesAudioClipLoader` holds one handle per clip: a music track is released when it stops, a sound group when its handle is disposed.

### 4.8 Firebase on the Client

| Service | Used for |
|---|---|
| Auth | Anonymous sign-in; linking a Google account later. The ID token goes to the server |
| Crashlytics | Crashes and non-fatals (protocol errors, desyncs) |
| Analytics | Funnel: install → first match → first win → first table with an entry. BigQuery export when a dashboard needs it (§8.4) |
| Remote Config | Client feature flags, the active theme id, `min_client_version`. Stakes and rewards are server configuration (§8.3) |
| Cloud Messaging (later) | Push: "your daily reward is ready", "a weekend table has opened". It needs Google Play services on the device |

Products are added one at a time, each proven by a build on a device, starting with Auth and Crashlytics in M2 (§14).

- **Exceptions are non-fatals.** Crashlytics reports what reaches the Unity log, and the client logs the exceptions it handles through `ILogger.LogException`. Counting them as crashes would make the crash-free rate meaningless.
- **No Google Play services, no Firebase.** The step only checks for them, and does not open the SDK's repair dialog, which can wait forever behind the loading screen. Without them the player cannot sign in, so there is no online play. A known limitation: the menu reports this as a lost connection.
- **Two API keys.** The key in `google-services.json` is restricted to the package name and the release certificate. The Editor cannot sign its requests, so there Firebase starts with a key of its own from `client/UserSettings/firebase-editor-key.txt`, which is not committed.
- **Android libraries.** The External Dependency Manager writes the Firebase dependencies into the committed Gradle templates and resolves them during a build, not in the background. What it unpacks from the tarballs, and the files the Firebase plugins generate, are not committed. The build hooks of both plugins fail for scenes in a Content Directory, so `ContentSceneBuildHooks` skips them there.
- The Android dependencies of the SDK include Google Analytics, although the Analytics package is not installed. Its advertising permissions are removed from the APK (`AdPermissions`).

### 4.9 UI (uGUI)

The UI is standard uGUI with TextMeshPro, in portrait only. Screens and windows are assembled from shared widget prefabs, so a new window is mostly composition.

**Canvases.**
- Each child scene has one Screen Space – Camera canvas for its main screen, at sort order 0.
- Every window is a prefab with its own Canvas, so redrawing a window doesn't rebuild the screen under it. Windows are instantiated under a full-screen `Windows` rect at the end of the scene canvas, so their canvases are nested and inherit its camera and scaling; `IWindowService` turns on override sorting and gives them sort orders from 100 in steps of 10. The loading screen stays above everything at 1000.
- Changing one element makes Unity rebuild the batches of its whole canvas, but not of the canvases nested in it. So whatever changes every frame gets a nested canvas of its own, and whatever changes only when the state does stays in the screen's canvas. No finer split than that: elements of different canvases never share a batch, so each extra canvas costs draw calls. A nested canvas that takes taps needs its own `GraphicRaycaster`.
- The table splits by that rule, each part together with the feature that needs it: the turn timer bars on one canvas, the cards of the hand and the table on another, shared so that a card can fly from one to the other. The background, the opponent, the deck and the action bar stay in the scene's canvas.
- `CanvasScaler` on every canvas, the loading screen's included: Scale With Screen Size, reference 1080×2340, match height (1). The vertical scale is the same on every phone and the extra or missing aspect goes into the width: the canvas is 2340 units tall, 1003 units wide on a 21:9 phone, 1316 on 16:9 and 1755 on a 4:3 tablet. Layouts therefore lay out vertically in fixed units and stretch horizontally: panels and bars anchor to both sides, text that shares a row with buttons takes the width left over and ends in an ellipsis or shrinks (`PlayerHeader` name, `CurrencyPill` label and amount). A layout must still work at 1003 units wide.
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
- Prefabs live in `Prefabs/UI/Widgets`: buttons (`Button_Primary`, `Button_Secondary`, `Button_Round` and its `Button_Close` variant, `Button_GoldSquare`), `Panel` and `Panel_Inset`, `Badge`, `ProgressBar`, `CurrencyPill`, `PlayerHeader`, `TabButton` and `TabBar`, `UiSlider`, `UiSwitch`, `SettingsRow_Slider`, `SettingsRow_Switch` and `SettingsRow_Button`, `AvatarOption`, `Card`, `CornerOrnaments`, and the text presets `Text_Title`, `Text_Body`, `Text_Label` and `Text_Caption`. Larger widgets nest smaller ones, so a change to `Button_GoldSquare` reaches every pill. The text presets stand in for a TMP style sheet: a new label starts as an instance of one of them.
- A widget gets its own presenter, created by a factory from its parent presenter, only when it has its own logic and is used in more than one place.
- `ButtonFeedback` sits next to the `Selectable` of every tappable widget (`Button_*`, `TabButton`, `UiSwitch`). On a click of an interactable control it taps `IHapticsService` and plays its `SoundId` through `IAudioService`: `Click` on buttons, `Tab` on tabs, `Toggle` on the switch, `None` for silence. It receives both by method injection: widgets in a window get them from `IObjectResolver.Instantiate`, and the MainMenu scope injects its scene canvas through `autoInjectGameObjects`.
- `ISwitchView.SetOn(on, animate)` slides the knob with LitMotion (0.15 s). A hidden switch, or one told not to animate, jumps straight to its place, so a window paints its initial state without motion; the settings presenter passes `animate: false` in performance mode.

**Main menu.**
- The MainMenu scene has one root canvas: the felt, its cloth and the wood frame run under the notch, the frame over the `TabBar`'s edges; inside `SafeAreaFitter` sit the header (`HeaderView`: the `PlayerHeader` widget with the player's avatar, name and rating, and the settings button), the wallet (`WalletView`: two `CurrencyPill`s), the content area (`ContentView`) and the `TabBar`. `MainMenuLifetimeScope` holds the views and calls `InstallMainMenu`.
- `MainMenuNavigation` owns the current tab (`MainMenuTab`, whose order is the tab bar's, left to right; an EditMode test taps each tab of the `TabBar` prefab and fails if it reports another index). `TabBarPresenter` turns a tap into `Open`, and the selection follows the model. `ContentPresenter` shows `EventsView` on the Events tab, `HomeView` on the Home tab and `ShopView` on the Shop tab.
- The header and the wallet read Root's `IProfileModel` and `IWalletModel`. The rating stands under the player's name, and gold is the coin balance. Only the pill of the crystals has a "+", which opens their shelf in the shop: gold is not sold (§7.6). `ProfileSync` (Root) fills both models from the copy on the device at launch, or with the starting values of a new player when there is none, and then from the server (§4.6).
- Home shows one table at a time. `TableCarousel` (`Prefabs/UI/MainMenu`) builds a `TablePage` and a dot for each table of `TableCatalog`, however many the server sends, and turns by a swipe or an arrow, both of which only ask for a table: `HomePresenter` keeps the index and answers with `TurnTo`. The pages slide on a nested canvas of their own; the arrows and the dots, which change only with the table, stay in the menu's. The menu opens at the dearest table the player's rating and coins allow, or at the free one while it invites to the tutorial. A table the rating has not opened lies face down under a lock.
- A reload keeps the table the player is looking at, by its id, and goes to the dearest within reach when that table is gone. The menu asks for the tables when it opens, when the player opens the Events tab, and after a refusal that says they have changed: the table is closed, or its rating threshold is higher than the menu showed. The cards of a page are decoration: the prefab holds a few hands, dealt by the place of the table, and later tables repeat the last one.
- Until the first answer of the server there are no tables: the felt stays empty, and the panel in the place of the Play button says that they are loading or that the load is being repeated. The same menu stands in the Editor while a recorded match is played.
- Events is a vertical scroll with a block for each running event of `TableCatalog`, the one that ends first on top: its picture with the time it has left, its name, the prize and a Play button of its own, which starts the same `OpponentSearch` as Home. The time left counts down from the duration the server sent, not from the clock of the device, and the end of an event only makes `TableCatalog` ask the server again. The client owns the name and the picture of each `EventTheme`; one it does not know looks like `Special`.
- Shop is a vertical scroll of three shelves: crystals, card backs and felts (§7.6). A tap on a look opens a window that shows it on the table with one button: buy, use, or what is missing for it. A tap on a pack of crystals opens the store's payment window (§7.7), which the game does not draw, except for the test store's. The game's own window then says what came of the payment.
- Where a table cannot be played, on Home or in an event, a dark panel takes the place of the Play button and names the reason: the connection first, then on Home the missing tables, then the missing rating, then the missing gold. The last two only choose what the menu offers: the server checks both again at the join and can refuse it (§4.2).
- A tap on the player in the header opens the profile window, the settings button the settings window; a failed open is logged through `ILogger`. `ProfilePresenter` offers a name that keeps to `NicknameRules` for saving, and only while connected, because the saved profile comes back over the realtime connection. Play starts `OpponentSearch`, and `SearchView` (the prefab `SearchPanel`, also on the table's canvas for "Play again"), a panel of the scene canvas under the windows, covers the menu until the table opens, the player cancels or closes a refusal.

**Tutorial.** The first match of a new player teaches the game (§6.5). The server decides what can be played, the client only explains it.
- The menu covers everything but the Play button of the free table, and the button to skip. Skipping holds until the next launch.
- At the table `TutorialSteps` derives what there is to explain from the match state alone, so the client doesn't know the deal or its script, and after a reconnect the explanation goes on from the state the snapshot brings. `TutorialGuide` shows each step once. After the guided rounds a rule is explained when the player first meets it: a transfer, taking the cards, the empty deck.
- An explanation darkens the screen around its subject (`SpotlightView`, in the UI assembly because both scenes use it), blocks every touch and waits for its button. A move darkens and blocks nothing: the player sees the card, its way and its place, and the server's `AvailableActions` leave no other move.
- `SpotlightView` has no mask and no shader. Four dark images lie around the target and take the touches there; the target stays free or gets a transparent cover. The same four images are the darkness and the lock, so the two can't disagree.
- The ways out of the table are hidden while the tutorial runs: the button of the match menu and "Cancel" before the deal. The settings stay within reach, and the result screen has its exits again.

**Settings.**
- `SettingsService` (Infrastructure, registered in Root) owns the settings and implements both `ISettingsModel` (read-only reactive properties: music and effects volume from 0 to 1, vibration, performance mode) and `ISettingsService` (the setters, which clamp volumes). Readers depend on the model; only the settings window writes through the service.
- They live on the device, not in the player's profile: `PlayerPrefsSettingsStore` (`ISettingsStore`) loads them when the service is built. A slider reports every frame of a drag, so the service saves once nothing has changed for 30 frames (`DebounceFrame` on the injected `FrameProvider`). It also saves unsaved changes when the app loses focus (`IAppLifecycle.Backgrounded`), because Android may kill a backgrounded app without quitting it, and on dispose.
- `SettingsPresenter` binds `ISettingsView` (two `ISliderView`s, two `ISwitchView`s) to the model and the service, and its language button to `ILanguageService`. The window is `Window_Settings`, opened from the header's settings button.
- `HapticsService` (Root) taps only while vibration is on, through `IVibrator`: `AndroidVibrator` calls `Vibrator.vibrate(VibrationEffect.createOneShot(…))` over JNI on a device (API 26 is the minimum SDK), and `SilentVibrator` stands in for it in the Editor. `VibratePermission` (an `IPostGenerateGradleAndroidProject` callback in `Durak.Client.Editor`) adds `android.permission.VIBRATE` to the generated manifest.
- Performance mode lowers `Application.targetFrameRate` from 60 to 30 (`FrameRatePolicy`, Root) and turns off window and switch animations and card flights: a card appears in its new place at once. The pauses of the playback stay, or a bout would end unseen. Effects added later (particles) read the same flag.

**Sound effects.**
- Every sound effect has a `SoundId` and one entry in the `SoundCatalog` asset (`Configs/Audio/SoundCatalog.asset`, given to Root by the Bootstrap scene). An entry lists its variants (an Addressable clip with its own volume and pitch), a minimum interval between two plays, a `SoundGroup`, and whether the sound ducks the music. Code and prefabs name sounds, never clips: `ButtonFeedback` and `WindowFrame` serialize a `SoundId`, so a designer changes, adds or rebalances clips in one asset. `SoundId` and `SoundGroup` are serialized by value: append only.
- `IAudioService.Play(SoundId)` (`AudioService`, Root) picks a variant through `IRandom`, skips a repeat that comes sooner than the entry's minimum interval on `IAudioClock` (a clock that went back never holds a sound), and plays it on the next of eight `AudioSource`s under the Root object, so overlapping sounds don't cut each other off and each keeps its own pitch. The voices' volume is the variant's volume times the effects volume. `None` plays nothing; a sound whose group isn't loaded logs a warning and plays nothing. A catalog that names a sound twice fails when Root is built.
- The win and lose sounds duck the music, so the two don't cover each other: `AudioService` calls `IMusicPlayer.DuckFor` with the length of the clip, and `MusicPlayer` holds the music at a quarter of its volume for that time and then brings it back.
- Clips load per group through `ISoundBank.LoadAsync(group)` (the same `AudioService`), which returns a handle that releases the group's clips and stops the voices still playing them. Loading a group that is loaded or still loading is an error; a load that fails or is cancelled releases what it loaded. `UiSoundsStep`, an initialization step after the fonts, loads `Ui` and keeps it for the app's lifetime. If that load fails, the step logs it and the app starts without UI sounds rather than staying on the loading screen. `MatchSounds` (Gameplay scope) loads `Gameplay` when the table opens and disposes of the handle with the scope.
- `MatchSounds` follows `MatchPlayback.Shown`, so a sound starts with the movement it belongs to: the deal, a card played by either side, a beaten bout, taken cards, a draw. Two more are signals: the server now waits for the player (their `SeatClock` starts, as for the turn timer, or in the tutorial, which has no clocks, a move is offered), and the match is won or lost.
- An EditMode test fails if a `SoundId` other than `None` has no entry or more than one, if a variant's clip isn't Addressable, if a widget prefab or the popup window plays no sound or one outside the `Ui` group, if a clip doesn't preload its audio data on Android, or if the Bootstrap scene doesn't give Root the catalog. Clips preload their audio data, so the first play doesn't decode on the main thread.
- `WindowFrame` plays its `WindowOpen` and `WindowClose` sounds through `WindowService` as the window starts to show and to hide.
- Clips: `Sfx_Click`, `Sfx_Tab` and `Sfx_Toggle` come from Kenney Interface Sounds (CC0, licence in `Audio/UI/Kenney`); `Sfx_WindowOpen` and `Sfx_WindowClose` from Pixabay (Pixabay Content License, source and licence in `Audio/UI/License.txt`). The card clips come from Kenney Casino Audio (CC0, licence in `Audio/Gameplay/Kenney`); `Sfx_YourTurn`, `Sfx_MatchWon` and `Sfx_MatchLost` are synthesized for the game, the last two in the key and with the instruments of the menu music.

**Music.**
- Each scene picks its music in a `MusicPlaylist` asset (`Configs/Audio`: `Music_MainMenu`, `Music_Gameplay`): Addressable tracks in play order and a crossfade length. A designer changes or reorders tracks in the asset; the player only sets the music volume. Both tracks come from Pixabay (Pixabay Content License, sources and licence in `Audio/Music/License.txt`).
- `SceneLifetimeScope` has a `_music` field. When it is set, the scope registers `SceneMusic`, an entry point that hands the playlist to `IMusicPlayer` once the scope is built, so `MainMenu` and `Gameplay` get music the same way, without code of their own.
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
- No TextMeshPro asset is in a `Resources` folder. Everything in `Resources` ships in the player whether used or not, and `TMP Settings` there would drag its default font into the player while the scenes that use it carry a second copy in their Addressables group. Instead `TMP Settings` and the font assets sit in the `Boot` group, and `TextMeshProAssetsStep` (Root, after the Addressables step) loads them asynchronously and keeps them for the app's lifetime. It then answers TMP's own `Resources.Load("TMP Settings")` through a `ResourcesAPI` override (`TextMeshProSettingsResources`) and `<font="Name">` tags through `TMP_Text.OnFontAssetRequest` (`TextMeshProFontCatalog`), both undone on dispose. Nothing may show TMP text before that step: the prefab of the loading screen has none (§4.2). In the Editor, `EditorTextMeshProSettings` installs the same override backed by the AssetDatabase; Play Mode replaces it and restores it on exit. A new font asset under `_Project` goes into `Boot` with the `tmp_font` label; an EditMode test fails otherwise. The LiberationSans assets of TMP Essential Resources stay out of every group: only TMP's sample shader graphs reference them, so they never ship. Another EditMode test fails if a scene in Build Settings (today only `Bootstrap`, with the loading screen) depends on a TMP asset or a TMP text component, since those scenes show before the step has run. Sprite assets for `<sprite>` tags would follow the same path through `OnSpriteAssetRequest`.

**Texts and languages.**
- English and German, on Unity's built-in localization module; the `com.unity.localization` package is not used. `LocalizationSettings` and one string table, `Texts`, are in `Configs/Localization`. The settings reference the table directly and the build adds them to the player, so texts are not Addressables and presenters read them synchronously.
- `LocalizedTexts` (Root) initializes the module before the first scene opens. Code asks `ITexts` for a `TextId`, whose names are keys of the table. Every sentence has a key of its own, and none is put together from translated words; numbers and plural forms are smart strings.
- A label that never changes carries a `LocalizeStringEvent` in its prefab or scene and needs no code. A base widget (`Button_Primary`, `SettingsRow_Switch`) keeps a sample text; the instance gets the component.
- The game starts in the phone's language, or in English when it has no table for it. `ILanguageService` switches to the next language and saves the choice; until the player makes one, nothing is saved. A presenter whose text can be on screen during the switch combines its source with `ITexts.Language`.
- A new language is a locale in the settings, its column in the table and any glyphs the font atlases lack. EditMode tests fail on a missing translation, a lost placeholder or a missing glyph.
- Not translated: player names, card ranks, "VS" and the logo.

**Art pipeline.** `Durak/UI/Generate Art` (`Durak.Client.Editor`) draws the panels, buttons and other plain shapes of the UI from `UiSpriteCatalog`, which records each shape's size, radius, gradient, border or metal rim, highlight, shadow and 9-slice border; `FeltTextures` draws the gradients of the six felts and their swatches for the shelf. It also rasterizes the icons, sets the import settings of the sprites and textures, creates the theme asset if it is missing, adds default colours for tokens the asset lacks without overwriting existing ones, and builds the `UI_Common` sprite atlas (ASTC 4×4 on Android). Icons and suits are drawn as SVG in `client/ArtSource/UI/`, which is gitignored: the generator tessellates them with Unity's vector graphics module, rasterizes them on the CPU into 128 px PNGs under `Art/UI/Icons` and `Art/UI/Suits`, and only the PNGs are committed. Without the sources, as in a fresh clone, the generator keeps the committed PNGs. Rerunning the generator is safe: files are overwritten in place, so GUIDs and references stay.

What a formula can't draw is painted: the cloth, the wood frame of the menu, the rim of the table, the ornaments, the logo, the coin and the portraits. So are the ranks on the place of a transfer, cut from the same glyphs as the ranks on the cards. They come from image models and scripts outside the repository, and `Art/UI/Paintings/License.txt` names the licences. The generator neither draws nor overwrites them. What is shared or small lies in `Art/UI/Paintings` and is packed into `UI_Common`; the three large ones are textures of their own in `Art/UI/Textures`, loaded with the scene that shows them. Each is painted once and reused: the frame repeats its sides as a tiled 9-slice, the rim is one half and its mirror image, and `CornerOrnaments` turns one corner four ways. The cloth is black and white fibres with alpha over the gradient, so another colour of felt needs no new picture. The project blends in linear space, so semi-transparent art made for sRGB, like the cloth, has its alpha converted before the import. The portraits are the avatars a player chooses from and the bot's own. `AvatarPictures` (`Configs/UI`) says which picture belongs to which `AvatarId`; an id the client does not know, chosen in a newer version, is shown as the first one.

The generator doesn't draw the cards either. Each of the 36 has a whole picture in `Art/Cards`, and `CardFaces` (`Configs/UI`) says which picture belongs to which card. One picture instead of a background, a rank and suits lets a card look like a real one, and the cards of a hand draw from one texture; the price is the `Cards` atlas of 4096×2048 (ASTC 4×4, about 8 MB). The pictures are 360×504: a card in the hand is 294 units wide, so they stay sharp on a 1080-pixel screen. The card backs lie in the same atlas, because one is always drawn next to them. The pictures were generated with an image model and assembled by a script, both outside the repository, as is the script that recolours the first card back into the other five; the model's licence is in `Art/Cards/License.txt`. The suit icons of `Art/UI/Suits` remain for the trump that is shown once the deck is empty.

The app icon (`Art/AppIcon`) is an adaptive icon with three layers: background, foreground and the monochrome one for themed icons on Android 13 and later. The lowest supported Android draws adaptive icons, so there are no legacy ones. The layers and the pictures of the loading screen (`Art/Loading`) are painted too, by an image model and scripts outside the repository, and a `License.txt` in each folder names the licences. The icon and the logo show the same jester's hat; everything the icon needs stays inside the circle every launcher shows.

---

## 5. Client-Server Protocol

### 5.1 Channels

| Channel | Transport | Used for |
|---|---|---|
| REST `https://<service>.run.app/v1/*` | HTTPS + JSON | The table catalog, the shop, the daily reward, match history |
| Realtime `wss://<service>.run.app/ws` | WebSocket + MessagePack | The profile, matchmaking, gameplay, presence |

Both are served by the same process at the Cloud Run service's own address (§9).

### 5.2 Envelope

```csharp
[MessagePackObject]
public sealed record Envelope(
    [property: Key(0)] MessageType Type,  // ushort, append-only
    [property: Key(1)] uint RequestId,    // chosen by the client for a request and echoed in its reply; 0 otherwise
    [property: Key(2)] byte[] Payload);
```

Positional records compile in Unity and on netstandard2.1 because `shared/Durak.Contracts/Runtime/IsExternalInit.cs` provides the compiler type they need.

Both sides read and write messages through `ProtocolSerializer`. It allows only the formatters MessagePack generates at compile time, so a type IL2CPP could not serialize fails in the server tests already.

The envelope has no sequence numbers. TCP already orders what is sent on one connection, and nothing is resumed across connections: a reconnect never replays missed messages (§5.6). What has to stay ordered across connections is the state of a match, and that is the `StateVersion` inside the match messages (§5.5).

### 5.3 Messages

**Client → Server**

| Message | Fields |
|---|---|
| `Hello` | `ProtocolVersion`, `IdToken` |
| `QueueJoin` / `QueueLeave` | `TableId`: a table of the catalog, which names the stake and the turn time (§7.4). `WantsTutorial`: the search is for the tutorial (§6.5) |
| `TableReady` | `MatchId`: the player's screen shows the table of this match |
| `Concede` | `MatchId`: the player gives this match up and loses it |
| `Attack` | `StateVersion`, `Card` (the first card of a bout or a card thrown in) |
| `Defend` | `StateVersion`, `AttackCard`, `Card` |
| `Transfer` | `StateVersion`, `Card`: the defender adds a card of the attack's rank and becomes the attacker |
| `Take` | `StateVersion` |
| `Done` | `StateVersion` ("beaten" / pass) |
| `TakeBack` | `StateVersion`: the player pays to get the card they played last back into the hand |
| `Ping` | — |

**Server → Client**

| Message | Fields |
|---|---|
| `Welcome` | `PlayerId`, `ActiveMatchId?`, `IsNewcomer`, `IsTutorialActive`: the last two are for the tutorial (§6.5) |
| `UpdateRequired` | `MinVersion`, `DownloadUrl` |
| `SessionReplaced` | The player connected somewhere else; this connection is closed |
| `QueueRefused` | `Reason`: the table is closed, the rating is below its threshold, the coins do not cover the entry, or a join without a table found no match to return to. It echoes the `RequestId` of the join |
| `MatchFound` | `MatchId`, `TableId`, `Seats` (the name and avatar of each player, or that a bot plays the seat), `Seat` (the receiver's own), `Rules`, `IsTutorial`. The first `MatchSnapshot` follows once the players are at the table |
| `MatchSnapshot` | `StateVersion`, `View`, `AvailableActions`, `Clocks`, the status of every seat. Sent when a player joins or rejoins a match |
| `MatchUpdate` | `StateVersion`, `Events`, `View`, `AvailableActions`, `Clocks`. Sent to every player after each accepted command |
| `CommandReply` | `Outcome`: accepted, stale, or rejected with the reason |
| `SeatStatusChanged` | `Seat`, `Status`: connected, disconnected, played by a bot. Sent to the other players; the state and its version stay the same |
| `MatchEnded` | `MatchId`, `RatingDelta`, `Prize` of the player who receives it. Follows the last `MatchUpdate`, which already names the durak, once the result is stored. It never comes if the result could not be stored |
| `ProfileChanged` | `Nickname`, `Avatar`, `Coins`, `Rating`, `Version`, `Crystals`, `CardBack`, `Felt`: the whole profile as it stands now. Sent after every `Welcome` and after every change. `Version` grows with every change: the profile of a sign-in and that of a match result can overtake each other, so the client drops one with a lower version than it has |
| `Error` | `Code`, `Message` |
| `Pong` | — |

- `View` is the match as this player may see it: own hand, opponents' card counts, table, trump, deck and discard sizes, attacker, defender, phase. The server builds it with `DurakGame.GetViewFor`.
- `Events` say what happened, for animation: `CardAttacked`, `CardDefended`, `CardTransferred`, `CardTakenBack`, `TakeDeclared`, `PlayerDone`, `TrickBeaten`, `CardsTaken`, `CardsDrawn`, `TurnChanged`, `Conceded`, `GameEnded`. They carry only what every player may know; a drawn card is a count. An event is one flat record with a `Kind`, not a MessagePack union: a client skips a kind it does not know, while an unknown union key would make the whole message unreadable.
- A player inside a match is a seat: an index into the players in playing order. `MatchFound` says who sits where. The names and avatars are those the players had when they joined the queue, and after a server restart those they have by then. A player who changes theirs during a match is therefore usually seen under the new one only in the next.
- `QueueJoin` has no reply when the player may sit at the table: `MatchFound` comes with `RequestId` 0 when there is a match. A join the server refuses (§7.4) is answered with `QueueRefused`. `MatchFound` names the table, so "Play again" joins the same one without anything handed over from the menu. A `QueueJoin` without a `TableId` is how the table returns to its match (§4.2): it finds the player's running match and never starts a search, and when no match is running, because it ended while the table was opening, it is answered with `QueueRefused`. The tables bump `ProtocolVersion`, and the minimum version moves with it: a client from before them cannot name a table and is told to update (§5.6). A player whose match is still running returns to it and gets the same `MatchFound`, with the current snapshot once the match is dealt.
- A new connection may receive messages of the player's running match before `MatchFound`. The client ignores them.
- **A match is dealt when its players are at the table.** `MatchFound` only seats them. The cards, the first snapshot, the turn clock and a bot's first move come when every human seat has sent `TableReady`, or after a seating time for those who have not. A client from before `TableReady` is therefore dealt in late instead of being locked out, which is why the message did not bump `ProtocolVersion`. A command sent before the deal is stale.
- `QueueLeave` has no reply either. It ends the search; in a running match a bot takes the seat at once, and `QueueJoin` returns the player to it. A closed connection ends its search too, but holds the seat of a running match (§5.6).
- `Concede` has no reply. It ends the named match at once with the sender as the durak, and the last `MatchUpdate` carries `Conceded` before `GameEnded`. It names a player, not a connection, so a player in the menu can give up a match without returning to its table. A match that is not dealt yet is dealt first, because a client shows the end of a match only after its snapshot. The server ignores it for any match but the sender's running one.
- `Transfer` bumped `ProtocolVersion` to 2, and the minimum version with it (§5.6): a client from before it can neither show a transfer nor send one.
- `TakeBack` undoes the sender's last card for coins. The server alone decides when that is possible: only then `AvailableActions` holds the command, with its `Price`, and only then the client shows the button. The `StateVersion` of the command therefore names the price the player agreed to as well. It did not bump `ProtocolVersion`: a client from before it has no button for the action and skips the event, and still shows the right table, because the state comes from `View`. Only its status line is wrong: it counts the offer as a move and asks for one while the player can only wait. That is accepted.
- `Clocks` lists every seat the game is waiting for with the time it has left and the time of a whole turn (§5.5). A bot has no clock.
- **State comes from `View`, never from applying `Events`.** The client replaces its model from the view in every message and uses the events only to animate the change (§4.5). It cannot drift from the server, and it handles a snapshot and an update with the same code.

### 5.4 Match Sequence

```mermaid
sequenceDiagram
    participant C as Client
    participant S as Durak.Server (/ws)
    participant MM as Matchmaker
    participant M as MatchHost
    participant DB as PostgreSQL

    C->>S: Hello(protocolVersion, idToken)
    S->>S: verify Firebase ID token
    S-->>C: Welcome(playerId)
    C->>S: QueueJoin(tableId)
    S->>MM: Join(playerId, tableId)
    MM->>DB: the table and the profile
    MM->>MM: open? rating? coins?
    MM->>M: Create(seats, table, seed)
    M-->>C: MatchFound
    C->>S: TableReady(matchId)
    S->>M: post to the mailbox
    M->>DB: the match with its stake, the entries (one transaction)
    M-->>C: ProfileChanged, if an entry was charged
    M-->>C: MatchSnapshot(version 0)
    C->>S: Attack(version 0, 7♥)
    S->>M: post to the mailbox
    M->>M: version current? legal?
    M->>DB: append command 1
    M->>M: apply
    M-->>C: CommandReply(accepted)
    M-->>C: MatchUpdate(version 1) to every player
    Note over M: the defender's turn time runs out
    M->>DB: append the timeout command (Take)
    M-->>C: MatchUpdate(version 2) to every player
    Note over M: the last card is played
    M->>DB: result, prize, wallet, rating (one transaction)
    M-->>C: MatchEnded(ratingDelta, prize), ProfileChanged
```

### 5.5 Commands and State Versions

A match has a `StateVersion`: 0 at the deal, one more with every command it accepts and with every process that takes the match over. It is the only sequence number in the protocol, and it is the row number of the command log (ADR 0005).

- **State messages carry it.** An update's version is the previous one plus one. A client that sees any other number has lost its place: it reports the gap to Crashlytics and reconnects for a snapshot.
- **Commands name it.** A match command carries the `StateVersion` its sender was looking at, and the server applies it only while that is still the match's version. Otherwise the reply is `Stale` and nothing changes. A `Take` or `Done` that arrives late can therefore never act on a later bout than the one the player saw. `Concede` is the one exception: giving a match up means the same at every version, so it names its match instead, is applied whenever that match is running and gets no reply. It moves the version on like any other command.
- **Every command is answered.** `CommandReply` echoes the command's `RequestId` and says accepted, stale, or rejected with a reason. The reason is the engine's, except for a take-back the player cannot pay for: the engine allows that one and the match refuses it (§7.3). A command from a player with no running match is rejected as `GameFinished`.
- **Resending.** After `Stale` the client sends a card command once more only if it still means the same thing: the bout it was played into is still open and the newest `AvailableActions` lists it. That covers a card thrown in at the moment the defender moved. The client never repeats `Take`, `Done` or `TakeBack` by itself: the player decides again.
- **No idempotency keys.** A command that was applied has moved the version on, so a duplicate of it is stale. After a reconnect the snapshot shows whether the last command got through.
- **Turn time.** The server alone measures it. `Clocks` gives the time left for every seat the game is waiting for, and the client counts down from the moment the message arrives. No clocks are compared and no deadline is sent, so a wrong device clock changes nothing. The time starts anew with every accepted command. When it runs out, the server moves for the player: the defender takes, an attacker with cards on the table is done, and on an empty table it plays the card `EasyBot` would. The move is an ordinary step of the match with its own `StateVersion`, and it answers no command. An abandoned match therefore plays itself to the end.

### 5.6 Connection Reliability

- **Heartbeat:** `Ping` every 5 s; either side closes the connection after 15 s of silence.
- **Reconnect:** a disconnected player's seat is held for the reconnect window (15 s to start with) while its turn time keeps running; after that a bot plays the seat until the player returns. The client reconnects with a fresh `Hello`, and `Welcome` names the player's running match, which the server has rebuilt from its log first if it does not hold it. A client at the table compares that id with its own match: the same id means it asks for the match with `QueueJoin` and gets a snapshot, or only `MatchFound` while the match is not dealt yet, and any other answer means the match is gone and the client returns to the menu. Missed messages are never replayed.
- **A seat belongs to a connection:** the one that sent `QueueJoin`. Only its end starts the reconnect window and only its `QueueLeave` gives the seat away, so an old connection that is found dead late changes nothing, and a player who reconnects without asking for the match is still absent.
- **An empty table:** when every player has left, the match goes on at the pace of the turn timer instead of the bots' own (§6.2), so a player can still return to it.
- **One connection per player:** a new `Hello` replaces the player's earlier connection, which receives `SessionReplaced`. A client that was replaced does not connect again by itself, or two devices would keep replacing each other.
- **The platform closes connections.** Cloud Run ends a WebSocket after 60 minutes at most and may replace the instance at any time ([ADR 0003](adr/0003-cloud-run.md)). Every disconnect takes the same path on the client: back off, reconnect, take the snapshot.
- **A stopping server** has about ten seconds: it closes every connection with the WebSocket status 1001 (endpoint unavailable) and takes no more commands. The client treats it like any other disconnect. Its matches continue in the next process from their command logs ([ADR 0005](adr/0005-match-command-log.md)), so a planned stop and a crash are one case.
- **Authentication:** the ID token is verified once, in `Hello`. A connection lasts an hour at most, so nothing re-checks the token on a live socket.
- **Limits:** until its `Hello` is accepted, a connection may send nothing else and has 10 s to send it. Client messages are capped at 8 KB and rate-limited per connection. These are starting values and live in the server config.
- **Close statuses:** after 1008 (policy violation: a refused token, too many messages) the client takes a fresh ID token, tries once more and then stops: a valid token is refused once if Google signed it with a key the server has not loaded yet. After 1001 (the server stops), 1011 (the server cannot check the token or a join, read the profile, or read or write the command log now) or a lost connection the client backs off and reconnects.
- **Versioning:** `ProtocolVersion` in `Hello`; below the minimum, the server replies `UpdateRequired`. The minimum version lives in Remote Config and in the server config. A field appended to a message has a default value, so a payload written before the field existed still reads; a contract test reads payloads written by the previous version.
- **Android specifics:** on `OnApplicationPause(true)` the client closes the connection, so the server learns about the absence at once; on resume it reconnects without a retry delay and takes a snapshot.

---

## 6. Server (.NET 10)

### 6.1 Durak.Domain — the Rules Engine

A pure library with no I/O. It's the easiest part to cover with tests and the one to show in a code review.

```csharp
public sealed class DurakGame
{
    public static DurakGame Create(IReadOnlyList<PlayerId> seats, IRandomSource rng);
    public static DurakGame Create(IReadOnlyList<PlayerId> seats, IReadOnlyList<Card> deck, IRandomSource rng);

    public IReadOnlyList<PlayerId> Seats { get; }   // in playing order

    public CommandResult Execute(PlayerId player, GameCommand command);   // the events, or why the command was rejected
    public IReadOnlyList<GameCommand> GetAvailableActions(PlayerId player);
    public PlayerView GetViewFor(PlayerId player);   // projection with hidden information removed
}
```

- One mode: throw-in (podkidnoy) with the transfer (perevodnoy) in it, 2–6 players, 36-card deck, throw-in limit (6, or the defender's card count). A transfer is limited by the hand of the player it goes to: they must hold a card for every card they would face. `Create` takes a `GameRules` argument once there is something to choose.
- An available action is the command itself: `GetAvailableActions` returns `GameCommand` values.
- Events carry only what every player may know; a drawn card appears as a count. A player's own cards come from `GetViewFor`.
- The second `Create` deals a given deck. Rule tests use it to set up a position; the server always deals a shuffled standard deck.
- A card can be taken back by the player who put it down, until the opponent answers it or the bout closes, and three times a match. After that the draw has shown the player new cards, or the opponent has shown theirs. The game remembers the position before each such card and returns to it. It knows nothing of coins: the price and the payment are the match's (§7.3).
- `DurakGame.RulesVersion` is stored with every match (ADR 0005). It goes up with every change after which a stored seed and its commands play out differently; a test pins the games of the current version.
- The shuffle draws from `SeededRandomSource`, a SHA-256 counter stream over a 32-byte seed: the deck order cannot be worked out from the cards a player has seen, and a seed deals the same game on any .NET version. The server takes the seed from the system's cryptographic RNG and stores it with the match for replays and dispute review.
- Sources disagree on rule details: the limit of the first bout, who may throw in and in what order, throwing in after the defender takes, whether a draw exists. Each such point is a decision pinned by a test, and the ones worth offering to players become options in `GameRules`.

The engine grows with the features that need it:

- **With the match host:** which seats the game is waiting for, and the command played for a seat whose time ran out. The defender takes, a player who may only throw in is done, and an attacker facing an empty table plays its lowest card, because `Done` is rejected there.
- **With 3–6 players:** the order in which players went out, not only the loser.
- **With the search bot:** a game created from a given position, so a simulation can start from a sampled deal of the hidden cards.

### 6.2 Durak.Bots — AI

- `EasyBot` — heuristic: transfer an attack when that costs no trump, otherwise attack and defend with the lowest card that does the job, save trumps. It is a stateless function of a `PlayerView` and the available actions, so a bot knows only what a player in that seat knows.
- `HardBot` — Monte Carlo over sampled deals: it deals the hidden cards at random in a way that fits what its seat has seen, plays every candidate move out to the end on `Durak.Domain` with `EasyBot` in each seat, and picks the move that wins most often. `EasyBot` is already the playout policy, so the search adds little code, and its win rate against `EasyBot` is measured before it ships. ISMCTS, a search tree over information sets, replaces it only if it wins measurably more games.
- A search runs outside the match loop, and its move comes back as a command (§6.3).
- A bot (`EasyBot`) takes the seat of an absent player (§5.6) and fills the lobby when matchmaking waits longer than X seconds (and is labelled as a bot).
- A bot takes a moment before every move, in its own seat and in an absent player's, so that people can follow the game. `MatchOptions` holds the bounds. The moment is random and never drawn from the source that shuffles the deck: that one's seed is stored with the match and has to reproduce the deal alone. A new state makes the bot think anew; a seat status change does not, as long as the bot still has a move to make. While the opponent can still take their card back, the moment is long enough to do so (`MatchOptions.TakeBackTime`).

### 6.3 Matches, Connections and Matchmaking

One process holds every running match in memory ([ADR 0006](adr/0006-single-process-match-host.md)).

| Component | Project | Responsibility |
|---|---|---|
| `MatchHost` | `Durak.Matches` | One per running match: the `DurakGame`, a mailbox and the single loop that reads it, turn timers, bot seats, each player's messages (built from `GetViewFor`), the command log, the result |
| `MatchRegistry` | `Durak.Matches` | Finds a match by id and a player's match by player id; creates a match, rebuilds one from its log, removes a finished one |
| `Matchmaker` | `Durak.Matches` | A queue per table of the catalog (§7.4); fills empty seats with bots |
| `PlayerConnections` | `Durak.Server` | One live connection per player; delivers a message to a player by id |
| `PlayerConnection` | `Durak.Server` | One WebSocket: the receive loop, a bounded outgoing queue with a single writer, heartbeat, size and rate limits |

- **Only its loop touches a match.** Commands, timer expiries, bot moves and connection changes are posted to the match's mailbox (`System.Threading.Channels`) and handled one at a time, so match code takes no locks.
- **The loop never blocks.** It awaits the command log's write, for `MatchOptions.LogTimeout` at most. A write that fails or runs out of time ends this copy of the match and closes its players' connections (ADR 0005). A search bot computes on the thread pool and posts its move as a command with the `StateVersion` it was computed for, so a result that comes late is stale like any other command.
- **Timers come from the injected `TimeProvider`,** and the callback of a match's timer only posts to the mailbox.
- **Seating is part of the match, not of the matchmaker.** A host starts undealt and deals inside its own loop, on the `TableReady` of its last human seat or on its seating timer (`MatchOptions.SeatingTime`). The matchmaker and the registry only create the host and pass `TableReady` on.
- **The matchmaker takes a lock, not a mailbox.** Leaving and the timer that calls the bot are short steps that await nothing. A join is two such steps with the check of §7.4 between them, because the check reads the database: the first registers the join, the second seats the player. A join that was cancelled, replaced by a newer one or cut off with its connection during the check is no longer registered, so the second step drops it without an answer. The lock is always taken before the registry's. Before it seats a waiting player it asks the registry for a match of theirs: the opponent of an interrupted one may have brought it back in the meantime.
- **`Durak.Matches` has no reference to ASP.NET Core.** It references `Durak.Domain`, `Durak.Bots` and `Durak.Contracts`, and declares what it needs from outside as interfaces: sending a message to a player and closing their connection (implemented by `PlayerConnections`), what a join is checked against (`ITableCatalog` and `IPlayerProfiles`), the command log (`IMatchLog`), all three implemented by `Durak.Persistence`, and the writes of a match to the grant path: its entries at the deal, a take-back, the refunds of a void match and its result at the end. All but the result are methods of `IMatchLog`, because each of those wallet changes is one transaction with a row of the log or with the match's header. The result goes through `IMatchResults`, implemented by `Durak.Server`, which stores it with `Durak.Persistence` and tells the players. `Durak.Server` composes them.
- **The seam for scaling out.** Posting to a match by id and sending to a player by id are the only calls that cross the boundary of `Durak.Matches`. With several processes they become routed calls, which is the roadmap's scale-out step (§14) and gets its own ADR.

### 6.4 REST API (Minimal API)

```
GET  /v1/tables                # the tables open now: stakes and thresholds (§7.4); the events running now (§8.2)
PUT  /v1/profile               # the player's name and avatar (§7.1)
POST /v1/rewards/daily/claim   # once per server day; a repeat changes nothing (§7.5)
GET  /v1/shop                  # the offers open now and the looks the player owns (§7.6)
POST /v1/shop/purchases        # an offer paid for with coins or crystals; a repeat changes nothing (§7.6)
POST /v1/shop/payments         # a store's proof that crystals were paid for; a repeat changes nothing (§7.7)
PUT  /v1/looks                 # the owned card back or felt to use from now on (§7.6)
POST /v1/cheats                # coins, crystals and a rating for nothing; only where the settings allow cheats (§7.8)
GET  /v1/matches/history
GET  /v1/matches/{id}/replay   # event log for the replay viewer
```

Response bodies are records of `Durak.Contracts` (`Dto/`), written as JSON with camelCase names. A body is always an object, never a bare array, so a field can be added next to a list. `GET /v1/tables` returns `TablesResponse`: every table that is open now, by entry, lowest first, and every event that is running, the one that ends first on top. Both lists are the same for every player, and a table above their rating or coins is in them too, because the menu shows every open table. A closed table is in neither, so the client needs no clock to hide one. An event carries its table and the time it has left as a duration. A table that is open only for its events is in the list of events alone; any other table with an event is in both, with the prize the event pays. `PUT /v1/profile` takes a `PublicProfile` and answers without a body: the new profile reaches the client as `ProfileChanged`, like every other change of it, so the header has one source.

The shop works the same way. `GET /v1/shop` returns `ShopResponse`, the open offers and the looks this player may use. The other three requests answer without a body, and the new balance and the looks in use come as `ProfileChanged`: `ShopPurchase` names an offer, `ChosenLook` a look the player owns, and `StorePayment` a store with its proof, which is a text only that store's verifier reads.

Authentication is the standard `JwtBearer` with the issuer `https://securetoken.google.com/<project-id>` and the audience `<project-id>`, with no password store of our own. `Hello` verifies its `IdToken` with the same issuer, audience and signing keys: both take them from one place, so the keys are downloaded once. While the keys cannot be loaded, a request is answered with 503 and not with 401: the token is not to blame, and the client tries again later. `PlayerId` is derived from the Firebase uid (the first 16 bytes of its SHA-256), so a verified token names the player without a query. The uid is stored next to it, because it cannot be computed back. Admin endpoints for the LiveOps console sit behind a separate policy: only the console's service account may call them.

### 6.5 Tutorial

The tutorial is an ordinary match against `EasyBot` with three exceptions, and the rules engine knows nothing of it.

- **The deal is fixed.** Its seed is a constant that was searched for: with it the first two rounds show an attack, a throw-in, a defence and a trump, with the bot playing as it always does. The match is recognised by that seed, which is stored with every match, so a match rebuilt from its log is a tutorial again without a column of its own. A new `RulesVersion` or a change in `EasyBot` can change how the deal plays out; a test plays the guided rounds and fails when they no longer do.
- **The first two rounds have one move at a time.** `MatchHost` offers only the move of the script and rejects the others, although the rules allow them. After that every move is open but the take-back: a button that costs coins has no place in a lesson.
- **No turn has a clock.** `Clocks` is empty and a turn never expires, so reading costs nothing. The match ends with its player instead: one who leaves it, or stays away for `MatchOptions.TutorialReturnTime`, voids it, and so does a join that names a table. No bot takes the seat.

A player gets it while they have not finished a match (`match_participants` has no outcome of theirs). Nothing else is stored about it, so a player who closes the game halfway is invited again, and one who finished it never is. Winning pays the prize of the free table and moves the rating like any other match.

`WantsTutorial` is a wish. The server checks that the player is a newcomer and the table has no entry, and otherwise starts an ordinary search, so the tutorial can't be used to draw a known deal for coins. The bot joins after `MatchOptions.TutorialBotDelay` instead of the usual wait, and a search for the tutorial is never matched with another player.

The new fields have defaults, so `ProtocolVersion` stays: an older client gets ordinary matches, because it never asks for the tutorial.

---

## 7. Player Progress and Data Sync

### 7.1 Who Owns the Data

| Data | Owner | How it changes |
|---|---|---|
| Coins, rating, stats | **Server** | Only as a result of server events: a match dealt (the entry), a card taken back (its price), a match ended (the prize and the rating), a daily reward claimed, a look bought (its price). The client can't write them |
| Crystals, owned looks | **Server** | A payment the server has checked (§7.7), a look bought (§7.6) |
| The card back and the felt in use | Server (only an owned look) | A purchase puts the new look to use; `PUT /v1/looks` |
| Nickname, avatar | Server (validated) | `PUT /v1/profile` with both. `NicknameRules` in `Durak.Contracts` limits a name to what the game fonts can draw, so Cyrillic is out. Names are neither unique nor moderated |
| Settings (music and effects volume, vibration, performance mode) | **Client** | Kept on the device only (`PlayerPrefs`, §4.9) and never sent to the server: they describe the device, not the player |
| Profile cache on the device | Client | Cache only: shown at start, then replaced by the server's answer |

### 7.2 Data Model (Cloud SQL for PostgreSQL)

```
players(id, firebase_uid, nickname, avatar, card_back, felt, created_at, version)  -- version: of the whole profile
wallets(player_id, coins, crystals)
player_stats(player_id, games, wins, durak_count, rating)
tables(id, entry, prize, min_rating, turn_seconds, opens_at, closes_at, event_only)  -- the catalog, §7.4
events(id, theme, table_id, starts_at, ends_at, boost_prize)  -- the schedule, §8.2
matches(id, table_id, event_id, entry, prize, rules_version, seed, started_at, ended_at, result_json)
match_commands(match_id, seq, seat, command)  -- PRIMARY KEY(match_id, seq); a seat, because a bot has no player id; ADR 0005
match_participants(match_id, seat, player_id, outcome, rating_delta)  -- player_id is null for a bot
reward_grants(source_type, source_id, player_id, coins, crystals, granted_at)  -- PRIMARY KEY(source_type, source_id, player_id)
offers(id, currency, price, crystals, look, position, opens_at, closes_at)  -- what the shop sells; the reward is crystals or a look, §7.6
owned_looks(player_id, look, acquired_at)  -- PRIMARY KEY(player_id, look)
payments(store, transaction_id, player_id, offer_id, paid_at)  -- PRIMARY KEY(store, transaction_id); §7.7
```

A player's rows are created at their first sign-in, with a guest name, 1,000 coins and a rating of 1,000.

A row of `reward_grants` is one change of a wallet, in either direction: the entry of a match, the price of a take-back and the price of a look are grants with a negative amount. The primary key guarantees that an entry or a take-back is charged once and that a prize, a refund or a daily reward is granted once, even on a retry. A change that moves no wallet has no row here; what guards a match's result as a whole is in §7.3.

A match keeps the entry, the prize and the event it was dealt with, so a later change of its table's row or of the schedule does not reach them. `event_id` is null when no event was running at the table; through it the matches of one run of an event can be counted. The rating of its bot is not kept: it is the table's `min_rating` at the moment the result is stored. A table or an event that matches were played at cannot be deleted. The matches from before the tables belong to the free table, with its stake of that time.

The ids of `tables` are chosen by hand, and the database refuses a row that breaks the rules of a stake (§7.4). The migration inserts the first four tables once; from then on the rows belong to whoever edits the catalog (`infra/tables.sql`), and no deploy resets them.

`match_commands.seq` is the match's `StateVersion` (§5.5). `matches` and `match_commands` hold the seed and every hidden card, so only the server reads them.

### 7.3 "Match Ended" Flow

1. The last command of a game goes through the command log like any other, and the players see the end at once. The grant path then gets the result: the match, and for every seat its player and whether it won, lost or drew.
2. The grant path is one database transaction: the result in `matches` and `match_participants`, the rating and stats changes, and a `reward_grants` row with its wallet change for every wallet the result changes (the prize, or the refunds of §7.4). The result is guarded by the match's own row: the transaction sets `matches.ended_at` only where it is unset, and a run that finds it set changes nothing, so a rating is not moved twice for a player whose wallet the result left alone. The call is therefore retried freely, and a match found finished in its log but without a result gets one when one of its players signs in.
3. Each connected player gets `MatchEnded` and `ProfileChanged`. A player who is away finds the new values in the profile of the next sign-in.
4. The client updates `ProfileModel`, and the UI reacts through reactive properties.
5. A `match_ended` line goes to the server log for analytics (§8.4); it doesn't affect game logic.

**A result that is missing.** A result that cannot be stored is tried again a few times. If the process stops or gives up before it is stored, the log still holds the whole game, and the next sign-in of one of its players stores it. The same goes for a match everybody has left: with no connection open, Cloud Run may stop the instance before the bots have played it out (§9.1), and the match waits for a player to return. A match that cannot go on, because the rules have changed or one of its players has moved on to another match, is void: it gets an `ended_at` without outcomes, no rating changes, and in the same transaction every player gets the entry back.

A win pays the prize the match was dealt with, against a bot as well; a loss pays nothing, and a draw returns the entry. A refund is a grant of its own kind and not a prize, so `MatchEnded` names a prize of 0 after a draw and `ProfileChanged` brings the coins. Giving a match up is an ordinary loss, and so is losing one that a bot finished for an absent player: otherwise closing the game in front of an opponent would save the rating.

The grant path is the only code that changes coins, crystals or rating. It locks the rows in `players` of everyone it changes, in the order of their ids, before it reads their balances, so two changes of one player never work from the same old values. The entry at the deal, the price of a take-back, the prize, the refund of a drawn or voided match, the daily reward, the price of a look and the crystals of a payment all go through it, each with its own unique key.

**A take-back** costs 25 coins. Its charge and its row in the command log are one transaction, so a player never pays for a card that stays on the table and never gets one back for free, whatever stops halfway. The player then gets `ProfileChanged`. A player without the coins gets the command rejected and is told so, and nothing is logged; the offer is made all the same, because a match does not know the wallets of its players. A void match does not return the price: the card was taken back and played on with.

Rating is Elo with K = 32 for two-player matches, updated after every game; a draw is half a win, and a bot plays at the rating of its table (§7.4). Glicko-2 is built around rating periods of ten or more games per player and rates two-player games only. Tables of three to six get a ranking model (OpenSkill) when they arrive.

### 7.4 Tables and Stakes

A table is a row of the catalog: the entry, the prize, the rating it opens at, the turn time and, if it has one, the window it is open in. A table marked `event_only` is open only while one of its events runs (§8.2). Coins and rating are the whole of a player's progress; rating opens tables, and coins pay for a seat at them. What the shop sells (§7.6) is for show and gives nothing at a table.

- **The server owns the catalog.** The client shows what `GET /v1/tables` returns and decides nothing: when a player joins a table's queue, the server checks by its own clock that the table is open, the player's rating against the threshold and the wallet against the entry, and refuses the join otherwise.
- **The catalog is rows in the database,** so the tables on offer change without a client release and without a deploy. A row's entry is never edited: a table with another entry is a new row, and the old one is closed by its window. The entry a wallet was checked against at the join is therefore the entry the deal charges. The prize may change, by an edit of the row or by an event (§8.2); the deal reads it, not the join.
- **The entry is charged when the match is dealt,** in the transaction that writes the match with its stake, to every seat a player took at `MatchFound`. A player who leaves between `MatchFound` and the deal pays too: a bot holds the seat and the player may return to it (§5.3), so the seat is still theirs. Before `MatchFound` nothing is charged, so a search cancelled before a match is found is free. A cancel that crosses `MatchFound` on the wire is a leave like any other: the match is dealt, the entry is charged, and the player may return to the seat. That is accepted.
- **Coins that no longer cover the entry at the deal.** The join checked the wallet, but the shop can spend the coins before the deal: the game covers the shop during a search, yet a purchase sent just before it may still be on its way. The deal then fails as a whole: no match is stored, nobody is charged, and the players' connections are closed as after any failed write (ADR 0005), so they look for a new match. A wallet never goes below zero.
- **At a table with an entry, the prize is smaller than the entries together,** also while an event raises it. The difference leaves the economy: it is the sink that balances the free table and the daily reward, together with the looks sold for coins (§7.6). A drawn match refunds each entry, and so does a match that is voided (ADR 0005).
- **One table is free:** no entry, a small prize, no threshold, no window. A player without coins always has a game, and with the daily reward (§7.5) it is where coins come from.
- **A bot's seat pays nothing and wins nothing.** The player against it pays the entry and plays for the same prize. The bot plays at the rating its table opens at, and at the starting rating, 1,000, at a table without a threshold. The player's rating changes as against a player of that rating, so Elo itself bounds the rating that can be won from a bot: the further a rating is above the table's, the less a win adds. Coins are not bounded that way: the bot's seat pays no entry, so a player who beats `EasyBot` often enough gains coins at every table their rating opens. This is a known limit of a demo in which most seats are bots.
- **Each table has its own queue,** and the players in it are dealt in even if the table closes while they wait (§8.2). The turn time is the one the table had at the join; a match rebuilt after a restart takes the current one.

### 7.5 Daily Reward

One claim per server day (UTC). The amount is a setting of the server (§8.3), and the grant's unique key is the day, so a repeated claim changes nothing. The device's clock decides nothing. There is no streak.

To the player it is an event of every day, but it is neither a row of the schedule (§8.2) nor a block in the Events tab. It has a window of its own, which opens by itself when the player enters the game and the server says that a claim is open.

### 7.6 Shop

The shop sells looks, which are card backs and table felts, and crystals. Coins and crystals buy looks, and money buys crystals. Nothing sells coins: they are stakes (§7.4), and a stake must not be for sale. A look changes nothing in a match, and only the player who uses it sees it.

Everything on sale is a row of `offers`, whatever it costs, so one catalog answers what can be bought. An offer has two halves:

| Half | Owner | What it holds |
|---|---|---|
| **The deal** | Server, a row of `offers` | The id, the price and its currency, the reward, the place on the shelf, the window it is open in |
| **The picture** | Client, an asset of `Configs/UI` | The picture and the name of every look. The pile shown for an amount of crystals is the prefab `CrystalPile` |

- **A picture belongs to the reward, not to the offer.** A card back is drawn in the shop and on the table, so it is set up once, and the same look in a sale is a new row and no client change. A pack of crystals gets its pile by the amount, so a new pack needs no client change either.
- **`LookId` is an enum of `Durak.Contracts`,** like `AvatarId`, so the server cannot sell a look nobody has drawn. An offer of a look the client does not know, added in a newer version, is not shown.
- **The price and the reward of an offer are never edited.** Another price is a new offer and the old one is closed by its window, as with the entry of a table (§7.4), so what the player saw is what they pay. The database refuses two offers of one look at the same time. The first offers came with the migration; from then on no deploy changes the rows.
- **A purchase is one transaction:** the price goes through the grant path, the look becomes the player's, and it is put to use. A look the player owns is not sold again, so a repeated request changes nothing. A wallet never goes below zero.
- **A shelf shows the looks the player owns and the ones on sale.** The first look of each kind belongs to everyone, and a look that was bought stays when its offer closes. The server keeps which ones are in use, so they follow the player to another device.
- **One offer gives one reward.** Bundles, a limit per player and a bonus for the first purchase are tables to add when an offer needs them. Subscriptions are not planned.

### 7.7 Payments

Crystals are paid for in a store: Google Play and later perhaps the App Store. The store takes the money and gives the game a proof, and the server decides what the proof is worth. The first store is a **test store**: its window says that no money is taken, and the server accepts its proof without asking anyone. With it the whole path works in an APK from GitHub, where [Google Play does not accept payments](https://developer.android.com/google/play/billing/test).

1. The client asks the store to pay for an offer. The store shows its own window and returns a proof.
2. The client sends the proof to `POST /v1/shop/payments` with the name of the store. The verifier of that store says which transaction it proves, for which offer and for which player: the client gave the store the player's id.
3. In one transaction the server writes the payment and grants the crystals. The payment's key is the store and its transaction, so a proof pays once, however often and by whomever it is sent.
4. Only after the server says that the crystals are in the wallet does the client tell the store that the payment is finished. A store returns an unfinished payment again, after a restart of the game too, so the client repeats one that got no answer until the server answers. The test store does the same.

- **A store is a pair:** its adapter in the client and its verifier on the server. Google Play is another pair; the offers, the grant and the shop stay as they are. The id of an offer paid for with money is also its product id in every store. It keeps to [Google's rules](https://support.google.com/googleplay/android-developer/answer/1153481) (lowercase letters, digits, `_` and `.`), because an id cannot be changed there later.
- **The price on the button is the store's,** in the player's currency. `offers.price` of such an offer is in euro cents, and only the test store shows it.
- **A payment is honoured** even if its offer closed while the player was paying.
- **The server's settings list the stores it accepts** (`Payments:Stores`; `Payments__Stores__Test=false` on Cloud Run switches the test store off), and a payment keeps its store, so test payments can be told from real ones. The test store leaves the list before the first real sale. Until then anyone can have crystals for nothing, which is harmless: they buy only looks.
- **What real money needs first** (§14): a linked Google account, because an anonymous player who reinstalls the game is a new player and loses what they paid for; refunds, which the store reports to the server; a balance that reaches a player who is still connected to the server of before a deploy (§9.1); and an answer in time, because Google [returns the money](https://developer.android.com/google/play/billing/lifecycle/one-time) for a purchase that is not confirmed within three days.

### 7.8 Cheats

For development only: more coins and crystals, another rating, and a start as a new player. The Editor has them in the window `Durak/Cheats` (UI Toolkit), in every scene of a running game. A development build has them in a window of the main menu, behind a button in the profile window that a release build hides.

- **The server decides whether cheats exist.** `POST /v1/cheats` is mapped only where `Cheats:Enabled` is set, and only `appsettings.Development.json` sets it, so the cloud service answers 404 to whoever calls it.
- **A cheat goes the way of every other change.** The coins and crystals take the grant path under the source `Cheat`, so the journal tells them from earned ones, and the new values come back as `ProfileChanged`.
- **A reset is a new guest account, not a deletion.** The client signs out of Firebase, deletes its copy of the profile and quits; the next launch signs in as a new guest. The server knows nothing of it: the old player's rows stay, and nobody can sign in as them again. Clearing a player in place would have to undo the grants, looks and matches that the keys of §7.2 rest on. The quit is there because the running game keeps what it knows of the old player in memory. The settings of the device stay.

---

## 8. Live Ops

### 8.1 What Changes Without a Client Release

| Lever | Where it lives | State |
|---|---|---|
| The minimum client version | Server configuration (`MinProtocolVersion`); an older client gets `UpdateRequired` (§5.6) | Built |
| The tables on offer: stakes, rating thresholds, turn times, opening and closing | The table catalog (§7.4), edited with `infra/tables.sql` | Built |
| Events: their dates, their tables, a raised prize | The schedule of events (§8.2), edited with `infra/events.sql` | Built |
| The offers of the shop: prices, rewards, order, opening and closing | The catalog of offers (§7.6), edited with `infra/offers.sql` | Built |
| The daily reward's amount | Server configuration (§8.3) | Later |
| Client flags, the active theme | Firebase Remote Config (§8.3) | Later |

### 8.2 Events

An event is a row of the schedule: a period in which a table is worth coming to. The table says how it is played (the entry, the prize, the turn time), the event says when, under which name and, if it raises the prize, what the table pays meanwhile. The queue, the entry, the rating and the way back to a match are those of any table (§7.4).

| Event | Its table | Its row |
|---|---|---|
| **Timed table** | `event_only`: open only while one of its events runs | The period |
| **Blitz table** | `event_only`, with a short `turn_seconds` | The period |
| **Happy hour** | An ordinary one, such as the free table | The period and `boost_prize`, paid instead of the table's prize |

- **Weeks are scheduled ahead** by adding rows. An event that comes back is another row with the same table, so every run has its own id, and a match keeps the id of the run it was dealt in (§7.2).
- **The database refuses a broken schedule:** a period that ends before it starts, two events of one table at the same time, and a `boost_prize` that is not above the table's prize or breaks the rule of its stake (§7.4). The prize is checked when the event is written, not when the table's own prize is edited later.
- **Nothing runs when an event starts or ends.** The server sleeps while nobody is connected (§9.1), so nothing can depend on a job that fires then. The period is compared with the server's clock when it matters: when the client asks for the tables, at the join of an `event_only` table, and at the deal, which reads the prize.
- **A search that outlasts an event** is still dealt, at the table's own prize and as a match of no event. A match runs to its end at the stake it was dealt with.
- **An event does not open a table its own window has closed.**
- **The client only displays.** It counts down the time the server sent; whether the table is open is the server's answer to the join. `theme` chooses a name and a picture that ship in the APK, so an event nobody planned for takes the theme `Special`.
- Only running events are shown; one that has not started is not announced.

A mission with a player's own progress in it ("win five games this weekend") needs counters and rewards of its own, and a themed event (§8.3) changes the look of the game. Neither is a row of the schedule; both come later, if at all (§14). The daily reward is not a row either: it is open to each player once a day and belongs to no table (§7.5).

### 8.3 Config and Content

- **Remote Config (Firebase):** client flags, `min_client_version`, texts, the active theme id. A/B tests through Firebase A/B Testing on top of Remote Config.
- **Server configuration:** the table catalog, the schedule of events and the offers of the shop, the stores whose payments count (§7.7), the daily reward's amount, the minimum protocol version. The catalog, the schedule and the offers are stored in the database and read when asked for, so a change applies without a restart; they are edited with SQL until the LiveOps console exists (§8.5). The rest are settings of the service, so changing one is a new revision of the server and still no client release.
- **Content:** the event theme ships in the APK in the Addressables `Events` group and is switched on by a Remote Config flag.

### 8.4 Analytics

```
Firebase Analytics (client) ──► Firebase console ──export──► BigQuery: analytics_<id>.events_*
Durak.Server ──► structured log lines ──► Cloud Logging ──log sink──► BigQuery: game.events
                                                                     │
                                                       Looker Studio dashboard
```

- Server events: `match_started`, `match_ended`, `turn_timeout`, `reconnect`, `table_joined`, `reward_granted`. They are structured log lines, so they cost nothing to produce before anything reads them.
- The BigQuery half is added when a dashboard needs it: a log sink for the server's events and the Analytics export for the client's. Pub/Sub joins in only if something besides analytics has to consume the events.
- Client and server events join on `firebase_uid`, e.g. "how many players never come back after their first loss".
- A Looker Studio dashboard (free), with a screenshot in the README: DAU, matches per hour, average game length, reconnect rate, games per table.

### 8.5 LiveOps Console (stretch goal)

A small Blazor app on **Cloud Run** behind **Identity-Aware Proxy**: edit the table catalog, the schedule of events and the offers of the shop, see who's online and which matches are running, open a match replay.

---

## 9. GCP Infrastructure

### 9.1 Why One Cloud Run Instance

The server is one process ([ADR 0006](adr/0006-single-process-match-host.md)), so nothing has to travel between instances and it fits a Cloud Run service: reachable at any time, scaled to zero while nobody plays, with TLS on its own address. The settings and the alternatives are in [ADR 0003](adr/0003-cloud-run.md).

Cloud Run was built for short requests, and what it does to a long-lived server is designed for, not worked around:

| Cloud Run | Where it is handled |
|---|---|
| Ends a WebSocket after 60 minutes at most | Reconnect and snapshot (§5.6) |
| Stops an idle instance, with 10 seconds' notice | Recovery from the command log (ADR 0005) |
| May run two instances for a moment, and two revisions after a deploy | The log's unique `(match_id, seq)`: the process that rebuilt a match last owns it (ADR 0005) |
| Sends a new request to the new revision, while a WebSocket opened before the deploy stays with the old one | Not handled: what `PUT /v1/profile` or the shop changes is stored, but the player sees it only after their connection is renewed, at the latest when Cloud Run ends it. To be solved before real payments (M16) |
| Gives no CPU while no request is open | No timer has to fire while nobody is connected: an overdue one fires with the next connection, and a match whose process was stopped waits for a player to return (ADR 0005) |

GKE comes back when the server needs several processes (§14).

### 9.2 Resources

| Resource | Purpose | Notes |
|---|---|---|
| Cloud Run service | `Durak.Server`: REST, `/ws` and every running match | At most 1 instance (service level), minimum 0, 1 vCPU, request timeout 3600 s, request-based billing. Billed only while a request or a WebSocket is open |
| Artifact Registry | Container images | Negligible |
| Cloud SQL for PostgreSQL | Players, matches, command logs, grants, the table catalog | `db-f1-micro` with the Enterprise edition set explicitly; about $10 a month and the one fixed cost. Reached through Cloud Run's Cloud SQL connection (a Unix socket). About 25 connections, so the pool is capped |
| Secret Manager | The database connection string, with the password in it | The only secret. The server gets it as `ConnectionStrings:Durak` |
| Cloud Logging | Server logs and server events | The free allowance covers demo volumes |
| Firebase | Auth, Crashlytics, Analytics, Remote Config | Free at demo volumes |

Added later, each with the feature that needs it: Cloud Storage (match replays), BigQuery (analytics), Cloud Trace and Cloud Monitoring (OpenTelemetry), Cloud Messaging (push), Memorystore and GKE (several server processes).

**Keyless identity.** The service runs under its own service account. The Cloud SQL connection uses it, and so does the Firebase Admin SDK once a feature needs it (Application Default Credentials). GitHub Actions authenticates with Workload Identity Federation. There are no JSON keys anywhere, CI included.

**Setup.** `infra/setup-gcp.sh` creates the project's resources, holds the settings of the Cloud Run service and can be run again safely. A deploy from GitHub Actions changes the image only. Everything is in `europe-west1`: close to the players and in Cloud Run's cheaper price tier. The script makes up the database password on its first run and stores it nowhere but in Secret Manager. Terraform replaces the script when a second environment appears.

The $300 GCP sign-up credit, valid for 90 days, covers the start. A budget alert is set on the first day; it notifies and does not cap spending. The database stays on between demos: a stopped instance is still billed for its storage and its idle IP address, which together cost nearly as much as a running one. Only deleting it saves money.

**Local development:** `docker compose up -d` (PostgreSQL) → `dotnet run --project server/src/Durak.Server` → an Android device over USB + `adb reverse tcp:5211 tcp:5211` → the client connects to `ws://localhost:5211/ws`. Both addresses are in the `ServerConfig` asset; the choice is not, so it cannot be committed wrong: development builds use the local address, release builds the cloud service, and the Editor whichever is picked in `Durak/Server` (local by default, stored in `EditorPrefs`). Sign-in uses the same Firebase project as the cloud build.

---

## 10. Testing

| Level | What | Tools |
|---|---|---|
| Domain unit | Every Durak rule and edge case (transfer, throw-in limit, empty deck, draw) | xUnit, **FsCheck** (properties: "36 cards are always in play", "a defender can't beat with a lower card") |
| Match host | A whole match in-process: timeouts, stale commands, reconnect, bot takeover, a match rebuilt from its log equals the original | xUnit with `FakeTimeProvider`, an in-memory command log and a fake message sender; no sockets, no real waits |
| Integration | REST + WebSocket end to end, migrations, idempotent grants | `WebApplicationFactory`, Testcontainers (PostgreSQL) |
| Contract | Serialization matches on client and server, and a payload written by the previous contract version still reads | MessagePack round-trip tests in both projects |
| Client DI | Each scope's registrations live in an installer extension method (`InstallRoot`, `InstallMainMenu`), which an EditMode test builds into a plain `ContainerBuilder` and resolves its entry points, so a missing registration is caught before the game runs | VContainer `ContainerBuilder` in a test |
| Client EditMode | Presenters, `MatchService`, `RealtimeClient` (reconnect, sending) with a fake transport, `ApiClient` (refusals, a refreshed token) against a server on the loopback address | Unity Test Framework, NSubstitute |
| Client PlayMode | Smoke: Bootstrap → MainMenu → a match against a bot on a local server | Unity Test Framework |
| Load | Bot clients over WebSocket against the cloud: p95 turn latency, behaviour during a deploy | **NBomber** (`tools/Durak.LoadTest`) |

The load test belongs to the scale-out step (§14): its result (chart + configuration) goes in the README, along with proof that a deploy under load doesn't lose a single match.

---

## 11. CI/CD and Releases

**`server.yml`** (GitHub Actions):
`dotnet build` → `dotnet test` (+ coverage: a summary on the run page, the HTML report as an artifact) → GCP auth via `google-github-actions/auth` with **Workload Identity Federation** (no keys) → container image → push to Artifact Registry → deploy to Cloud Run → smoke test on `/health`. The .NET SDK builds the image, so there is no Dockerfile. Only a run on `main` can get Google credentials: the identity provider checks the repository and the branch.

The server applies the migrations when it starts, before it accepts a connection. A schema migration must leave the previous revision working: after a deploy that revision still serves its open connections ([ADR 0003](adr/0003-cloud-run.md)).

**`client.yml`**:
GameCI `unity-test-runner` (EditMode + PlayMode) → `unity-builder` (Android, IL2CPP, ARM64) → APK (the Addressables content build runs as part of the player build) as an artifact and in **GitHub Releases** on a `v*` tag. Until that build runs in CI, a release carries an APK built locally from the tagged commit.

**`ai-review.yml`**, on pull requests:
`.github/scripts/ai-review.sh` sends the diff, without Unity's serialized assets, to the Gemini API together with the rules of `AGENTS.md` as they stand on the base branch. It keeps one comment per pull request and updates it on every push with which earlier problems were fixed. It is a second opinion from a model that did not write the code and it sees only the diff and the names of the changed files left out of it, so it does not block a merge unless the `AI_REVIEW_BLOCKING` variable is set. It needs the `GEMINI_API_KEY` secret.

**Merge gate:** `main` takes a change only through a pull request whose `build-and-test` and `editmode-tests` jobs passed (the `Protect main` ruleset). Both jobs report on every pull request, because a required check that never starts blocks the merge; `editmode-tests` skips its work when the pull request leaves `client/` and `shared/` alone.

**Release management (even for an APK):**
- SemVer, `CHANGELOG.md`, tags.
- `ProtocolVersion` and `min_client_version`, with a demonstrable force-update scenario.
- Feature flags for unfinished features (trunk-based).
- One GCP/Firebase project to start with. A second one for production, with promotion through GitHub Environments and a manual approval, arrives together with Terraform; the client build takes the server address and `google-services.json` from its build profile.
- The application id and the release keystore are settled before the first Firebase product is added: Firebase identifies an Android app by its package name, and Google sign-in by the fingerprint of its signing certificate. The keystore lives in GitHub Secrets.

---

## 12. Security and Anti-Cheat

- `wss://` and `https://` only, on the service's `run.app` address with its Google-managed certificate.
- The server validates every command: whose turn, card in hand, does it beat. A command also names the state it answers (§5.5).
- A payment is worth what its store's verifier says, never what the client says (§7.7).
- The cloud service has no cheats: their endpoint exists only under the development settings (§7.8).
- Hidden information never leaves the server. The seed and the command log reveal every card, so only the server reads those tables.
- Cryptographic RNG for the shuffle, seed in the match log.
- Rate limiting (`Microsoft.AspNetCore.RateLimiting`) on REST and per connection on WebSocket messages. A connection that has not said `Hello` gets one message and a deadline (§5.6).
- No secrets in the APK (`google-services.json` is not a secret). The ID token is never logged, in the JSON debug mode either. The server runs under its own service account and CI uses Workload Identity Federation; the LiveOps console sits behind IAP.
- Firebase App Check is left out. For an app distributed outside Google Play, its Play Integrity provider cannot require the Play-recognized app label, so it would attest the device and not the APK, and it needs the app registered in the Google Play Console.

---

## 13. Observability

- **Logs first.** Structured JSON on stdout, which Cloud Run delivers to Cloud Logging. Every line about a match carries the match id, the player id and the `StateVersion`.
- **Correlation with the client.** The client sets the match id as a Crashlytics custom key and reports protocol errors and version gaps as non-fatals, so a problem seen on a device is found in the server log by match id and version.
- **Later, with scale-out:** OpenTelemetry traces (from `Hello` to `MatchEnded`) and metrics → Cloud Trace and Cloud Monitoring; a dashboard with players online, active matches, average queue time, reconnect rate and command validation errors (a sign of a client bug or a cheating attempt); an alerting policy on rising errors.

---

## 14. Roadmap

The order is risk first. M2 proves the whole path from a commit to a device and to the cloud with nothing on it, and every milestone after it is a slice that can be played, not a layer.

| Milestone | Status | Outcome | Demonstrates |
|---|---|---|---|
| **M0. Foundations** | Done | Monorepo, `Durak.Contracts` as a UPM package, CI for both sides, the first ADRs | Architecture, CI |
| **M1. Domain + Bots** | Done | Rules engine with tests, EasyBot, a console bot-vs-bot runner that replays a game from its seed, test coverage in server CI | Pure C#, testing, AI |
| **M2. Hello, production** | Done | Nothing playable, everything connected. The final application id and release keystore; an Android IL2CPP build with Firebase Auth and Crashlytics, checked on a device together with what is already built (back button, safe area, haptics, audio); a MessagePack round trip on the device; `Durak.Server` on Cloud Run with a WebSocket echo, deployed by GitHub Actions; the device reaches it over `wss://` | The delivery path, end to end |
| **M3. Match slice** | Done | 1v1 throw-in against a bot or a player, through the cloud: protocol messages, Firebase token verification in `Hello`, the match host, turn timers, snapshot and reconnect; the Gameplay scene with table, hand, card animations, turn timer, result screen and sound; an Editor tool that plays a recorded match into the Gameplay scene | **Server-side game logic**, UI/UX, animation, audio, tools |
| **M4. Accounts & Progress** | Done | Profile, wallet and Elo rating through the idempotent grant path, PostgreSQL on Cloud SQL, the command log (ADR 0005) | Progress sync, **Firebase**, **GCP** |
| **M5. Tables** | Done | 1v1 throw-in at tables with stakes (§7.4): the catalog in the database with a free table and tables that open and close by the server's clock, a queue per table, the entry charged at the deal and the prize at the end, the rating threshold checked by the server; the server's catalog in the menu, "Play again" at the same stake | Server-side economy, **live operations**, UI/UX |
| **M6. Showcase** | Planned | The README of §15 with a 60–90 s video, the APK in GitHub Releases, the built / not built table, "How I used AI" | Presentation |
| **M7. Events** | Done | A schedule of events on the server with timed tables, blitz tables and happy hours, and the Events tab with a countdown (§8.2) | **Live operations** |
| **M8. Transfer** | Done | The transfer as part of the main mode, not a mode of its own: `Transfer` in the protocol, its gesture and the change of roles on the table, the rules engine with its tests and properties, and `EasyBot` | Rules depth, **server-side game logic** |
| **M9. Stronger bot** | Later | `HardBot` on sampled deals, with its win rate against `EasyBot` measured and published | Game AI |
| **M10. Localization** | In progress | Done: English and German on Unity's built-in localization, every player-facing text by key with plural forms, a language switch in the settings. Left: French, Spanish and Italian, the glyphs the font atlases lack (`œ`, `Œ`, `„`), layouts checked with the longest translations | Localization, UI/UX |
| **M11. Remote Config & theme** | Later | Remote Config flags with the minimum client version in them, a themed event (Addressables content in the APK, switched on by Remote Config) | **Live operations** |
| **M12. Full table** | Later | 2–6 players, finishing order, OpenSkill rating | Rules depth |
| **M13. Scale-out** | Later | Several server processes: Orleans or routing by match id, GKE, Terraform, OpenTelemetry, a load test with a deploy under load. Each step with its own ADR | Distributed systems, DevOps |
| **M14. Take back** | Done | A player takes their last card back for coins: `TakeBack` in the protocol, the button with the server's price and the card's way back on the client, the rule in the engine, the charge written together with the command log | Server-side economy, **server-side game logic** |
| **M15. Shop** | Done | Card backs and felts for coins and crystals, crystals through the test store: the offers in the database, purchases and payments through the grant path, the Shop tab with its shelves and preview, the chosen looks in the menu and at the table (§7.6, §7.7) | Server-side economy, **live operations**, UI/UX |
| **M16. Google Play payments** | Later | Linking a Google account, the Google Play pair of adapter and verifier, refunds, the test store switched off. The App Store would be one more pair, but first an iOS build | Payments, **Firebase** |
| **M17. Tutorial** | Done | The first match teaches the game: an invitation in the menu, a fixed deal against the bot whose first rounds offer one move at a time, hints at the table that explain each rule when it is first met (§6.5) | **Server-side game logic**, UI/UX |

Without a milestone yet: the daily reward (§7.5), a mission with a player's own progress, FCM push, the analytics pipeline to BigQuery, the LiveOps console, a replay viewer.

Dropped from the plan: tournaments, the leaderboard, chat and emotes, XP and levels. Tables with stakes took the place of what was dropped as the reason to play (§7.4), and their catalog with its events as the lever of live operations (§8.1).

---

## 15. README Checklist

1. A gameplay GIF or video (15 s) at the top.
2. One sentence that says what the project is and names no technology the repository does not use: *"Server-authoritative multiplayer Durak for Android: a thin Unity client and a .NET game server on Google Cloud, with Firebase."* Under it, what is built today.
3. A link to the APK in Releases.
4. A "built / not built yet" table that follows §14.
5. The architecture diagram (the mermaid chart from §2).
6. Links to the ADRs (the single-process match host, Cloud Run, the command log), `PROTOCOL.md`, CI and coverage badges; load test results and an analytics dashboard screenshot once they exist.
7. **"How I used AI"**: which tasks went to an AI assistant, how its output was reviewed (`AGENTS.md`, the code-review agent), which tests guard it, and what the review caught.
8. "What I'd do next at scale": several server processes, sharded matchmaking, multi-region, anti-fraud.
