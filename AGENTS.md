> Rules for every agent and tool in this repo (Claude Code, Codex, Cursor, anything else). Rules first, then `## Project Reference`, then `## Tool Bindings`.

## Stack & Targets
- Client: Unity 6 (`client/ProjectSettings/ProjectVersion.txt`), C#, IL2CPP, URP 2D. Android only, shipped as an APK. VContainer, R3, UniTask, Addressables, MVP, uGUI, LitMotion, Input System, Firebase SDK
- Server: .NET 10, ASP.NET Core (REST + WebSocket), EF Core + PostgreSQL. One process holds every running match in memory (`docs/adr/0006-single-process-match-host.md`). Runs on GCP (Cloud Run, Cloud SQL); Firebase lives in the same GCP project
- Shared: `Durak.Contracts` (netstandard2.1, MessagePack), referenced by the server and by Unity as a UPM package
- The design is in `docs/ARCHITECTURE.md`. Read the section for a system before changing it, and update the doc in the same change when the design moves
- The doc records decisions, boundaries and data ownership. Behaviour a test already pins (timings, fallbacks, edge cases) stays out of it

## Language
- Everything committed is in English: code, comments, docs, ADRs, commit messages, PR descriptions

## Workflow
- When a request leaves a design choice open, ask once, listing the options and your pick, before creating or restructuring files
- Build for the feature in the request. No service, option or failure path for a case no current feature reaches; list what you left out in the report
- Before adding a type to `Infrastructure`, `UI` or `Editor`, name the MainMenu, Gameplay or server feature that needs it now
- **After a feature, a refactor, a multi-file bug fix, a new or changed `LifetimeScope` registration, a change to `Durak.Contracts`, or any change to the match host, an endpoint or persistence code, run the `code-review` agent before reporting the work as done** (`## Tool Bindings`). Show its findings to the user; never apply them unasked
- Server: run `dotnet test` for the projects you touched. Client: run `tools/unity-check.sh`, which compiles in the open Editor and prints the errors; don't write polling loops for that. No Unity builds or Editor test runs unless asked; when asked, `tools/unity-check.sh --tests [filter]`
- Commit only when asked. Short commit messages; PR descriptions say what changed for the player first, internals after
- A PR holds code or assets, not both. Scripts with their `.meta` files and tests go first; the scenes, prefabs, `.asset` files, art and audio that use them follow in a PR of their own, together with the tests that load those assets. Each PR leaves `main` building and CI green: when an existing test needs the code and the asset in step (a catalog entry for every enum value), both go in one PR, and the test stays as it is
- Every PR carries its review. When you open a PR or push to one, have the `code-review` agent review the PR: it posts its findings and its summary there (`## Tool Bindings`). What a review in the conversation found before the PR existed, and what changed because of it, goes in the PR description under `Review`

## Coding Style
- Explicit access modifiers, `var`, early returns, no redundant `this.`. Unity objects are null-checked with `if (obj)`
- Comments only for what code can't say: a quirk forced by an SDK, engine or platform; code that looks wrong but is deliberate; tool directives. Everything else goes into a name, a type, a smaller method, an assert or a test. XML doc comments only on public types of `Durak.Contracts`
- KISS and SOLID: composition over inheritance, immutable data, no hidden shared state, constructor injection
- An interface needs a reason: a second implementation, a test that fakes it, a narrower surface than its class (a read-only model), a dependency that points up the assembly graph, or a framework that requires it. Otherwise register the concrete class
- Interfaces in their own files unless trivial or private
- Model the domain: enums, state machines and lookup tables instead of parallel booleans

## Client Rules
- **DI scopes:** Root → MainMenu | Gameplay (`docs/ARCHITECTURE.md` §4.2). Register in the narrowest scope a service can live in. `MainMenu` and `Gameplay` never reference each other; the asmdefs enforce it, so never add that reference
- A Root singleton never holds a reference to a child-scope object and never takes a callback from one. Child scopes subscribe to Root, not the other way round
- **Subscriptions:** every R3 subscription ends in `.AddTo(IScopeLifetime)`, or in a shorter-lived `CompositeDisposable`/`DisposableBag` that is disposed when its panel or list item closes. SDK wrappers unsubscribe from static SDK events in `Dispose`
- **R3:** declarative chains over imperative handlers. When a callback would capture, use the state overloads (`Subscribe(state, static (x, s) => ...)`, `Where(state, ...)`). Abstract time, randomness or an engine API only when a test fakes it; time-based code under test takes `TimeProvider`/`FrameProvider`
- **MVP:** the View is a `MonoBehaviour` with UI references that exposes input as `Observable<T>`. A screen or window view implements an interface when its presenter has behaviour worth a test. Widgets and leaf views are concrete. The Presenter is plain C#. Models expose `ReadOnlyReactiveProperty<T>`; only their owner (a service such as `MatchService`) writes them
- **Thin client:** no game rules on the client. What is playable comes from the server's `AvailableActions`. The client never decides an outcome, a reward or a balance
- **Async:** UniTask with the scope's `CancellationToken`. No `async void`. `.Forget()` only at a fire-and-forget boundary, never to drop an error you should handle
- Addressables go through `IAssetProvider`; a scope releases its handles when it is disposed. Root services whose loads don't follow a scope (Addressables initialization, scene loading, fonts, audio clips) call Addressables directly; `docs/ARCHITECTURE.md` §4.7 lists them
- No allocations in hot paths (`Update`, `LateUpdate`, tight loops): no LINQ, closures, boxing, string interpolation or concatenation
- Log through the injected `ILogger` (`UnityEngine.ILogger`, registered in Root), never `Debug.Log`. Caught `OperationCanceledException` is not logged

## Server Rules
- **Server-authoritative:** validate every client command (whose turn, card in hand, beats the attack). Never trust a value the client sends beyond its intent
- **Hidden information:** a message to a player contains only that player's cards; opponents appear as card counts. Per-player data is built with `DurakGame.GetViewFor`, never by filtering a full state at the edge
- `Durak.Domain` is pure: no I/O, no `DateTime.Now`, no `Random`. Inject `IRandomSource` and `TimeProvider`. The shuffle uses a cryptographic RNG and its seed is stored with the match
- **Match loop:** a match is touched only by its own loop (`docs/ARCHITECTURE.md` §6.3). Commands, timer expiries, bot moves and connection changes are posted to its mailbox. No blocking (`.Result`, `.Wait()`, `Thread.Sleep`) and no long CPU work inside the loop: a search bot computes outside it and posts its move. Timers come from `TimeProvider`
- **Commands name their state:** a match command carries the `StateVersion` its sender saw. The server applies it only at that version and never re-interprets a stale one
- **Restarts:** a running match survives a restart only through its command log (`docs/adr/0005-match-command-log.md`): append and await before applying, and send nothing that is not in the log
- **Idempotent side effects:** every wallet change (an entry, a prize, a refund, a daily reward) and every match result reach the same end state when retried or re-run after a crash halfway through. Use the unique keys on `reward_grants`
- Coins and rating change only through the grant path (`docs/ARCHITECTURE.md` §7.3), inside one database transaction
- Structured logging with message templates. No personal data beyond the player id

## Contracts & Protocol
- Shipped clients depend on `Durak.Contracts`. Changes are additive: MessagePack `[Key]` indices are append-only and never reused, and serialized enums are append-only
- A breaking protocol change bumps `ProtocolVersion` and keeps the old handling until `min_client_version` has moved past it
- Database schema changes go through an EF Core migration in the same change

## Tests
- Test game rules, protocol handling, state appliers, reconnect and anything that grants or spends. No tests for a widget that only forwards a value, for layout, or for an SDK wrapper
- A test must be able to fail. Before calling it done, name the production change that turns it red
- Never assert a value nothing set (`default`, an unstubbed mock). Stub a distinguishable value and assert that
- Tests build their own fixtures and assert what they supplied, not literals copied from config
- If the subject reacts to change, change something after construction
- Test through the public surface; no reflection on private members
- Game rules: xUnit, plus FsCheck properties for invariants (36 cards in play, a defender can't beat with a lower card). Match host: whole matches in-process, without sockets. Time: `FakeTimeProvider`, never real waits

## Project Reference
"Durak Online": a server-authoritative multiplayer Durak card game for Android, built as a portfolio project.
- Monorepo (`docs/ARCHITECTURE.md` §3): `client/` (Unity project), `server/` (`Durak.slnx`), `shared/Durak.Contracts`, `tools/` (console tools, built by `server/Durak.slnx`, and `unity-check.sh`, which checks the `client/` of its own checkout, so a worktree needs its own Editor), `docs/`. Anything marked *(planned)* in the §3 tree does not exist yet, including `docs/PROTOCOL.md`
- `shared/Durak.Contracts/Runtime/**/*.cs` is compiled twice: by Unity as the local package `com.durak.contracts`, and by `server/src/Durak.Contracts/Durak.Contracts.csproj` (netstandard2.1, C# 9, no implicit usings or nullable context). Code there must compile under Unity's C# 9: block-scoped namespaces, no C# 10+ features. Records and `init` setters work through the `IsExternalInit` polyfill in the same folder
- Server build settings are central: `server/Directory.Build.props` (warnings are errors), package versions in `server/Directory.Packages.props`. The SDK is pinned by `global.json` at the repo root. Build and test: `dotnet build server/Durak.slnx && dotnet test server/Durak.slnx`. The integration tests start PostgreSQL in a container, so Docker has to run
- The server applies EF Core migrations at startup. To add one, in `server/`: `dotnet tool restore && dotnet ef migrations add <Name> --project src/Durak.Persistence --startup-project src/Durak.Server`
- Unity ignore rules live in `client/.gitignore`; the root `.gitignore` covers .NET and tooling
- A new `*LifetimeScope.cs` gets overwritten by VContainer's script template when Unity creates its `.meta` (`ScriptTemplateModifier`). `VContainerSettings.DisableScriptModifier` doesn't help, because the settings instance exists only in Play Mode. After Unity imports a new scope file, check its content, rewrite it if needed, and force a reimport
- Default branch: `main`
- Architecture decisions go in `docs/adr/NNNN-title.md`

## Tool Bindings
- Code review: Claude Code runs the `code-review` agent (`.claude/agents/code-review.md`) proactively, as `## Workflow` says; `/code-review` runs the same review, and `/code-review <PR number>` reviews a PR and posts to it. Other tools follow `.agents/skills/code-review/SKILL.md`, the canonical spec
