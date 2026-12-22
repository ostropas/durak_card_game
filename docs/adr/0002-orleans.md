# 0002. Orleans for match and player state

- Status: superseded by [ADR 0006](0006-single-process-match-host.md) on 2026-12-22
- Date: 2026-12-21

> Superseded before any grain was written: one process holds every running match (ADR 0006), and it runs on Cloud Run (ADR 0003). The text below is kept as the record of the earlier decision, and Orleans stays the first candidate for running several server processes.
>
> Three notes for whoever reads it later:
> - `TestCluster`: the Orleans documentation now recommends `InProcessTestCluster` for tests.
> - "That rules out Cloud Run for the game server (ADR 0003)": ADR 0003 was planned as "GKE, not Cloud Run" and ended up recording the opposite choice.
> - Timers and reminders: a grain timer stops with its silo, and a reminder is meant for periods of minutes and longer. After a crash a match would have waited for its next command or reminder tick before its turn timer ran again.

## Context

The server is authoritative (ADR 0001), so it holds the state of every running match: deck, hands, table, turn timer. That state has three requirements:

- It lives in exactly one place for the length of the match.
- Commands against it are applied one at a time.
- With more than one server instance, the players of one match may be connected to different instances, and each of them must still reach the match and hear its events.

Player sessions, matchmaking queues, tournaments and chat rooms have the same shape: a small piece of state with an identity, a lifetime and messages addressed to it.

## Decision

Match and player state live in Microsoft Orleans grains.

- One grain per match (`MatchGrain`, keyed by match id) owns a `DurakGame`. Orleans runs a grain's calls one at a time, so match code takes no locks.
- `PlayerGrain`, `MatchmakerGrain`, `TournamentGrain` and `ChatRoomGrain` follow the same pattern.
- The silo is hosted in the same process as the ASP.NET Core endpoints (`Durak.Server`). Any instance accepts a WebSocket; a call to a grain reaches the instance that holds it.
- Grain events reach a player's socket through a grain observer registered by the instance that holds the socket.
- Turn timers are grain timers. Anything that must fire after a restart is a reminder.
- Locally the cluster is one silo with localhost clustering and in-memory storage. In the cloud, clustering, grain state and reminders use the ADO.NET providers on the project's PostgreSQL database.
- `Durak.Domain` does not reference Orleans. Grains call the engine; the engine knows nothing about grains.

## Alternatives

**One server instance with matches in memory behind a registry.** The least code, and enough for a demo. It stops at one instance: a second one needs routing to the instance that owns a match, a way to move events between instances and a rule for what happens when an owner dies. That is the part Orleans already provides.

**Stateless handlers with match state in Redis or PostgreSQL.** Every move becomes a read, a change and a write guarded by optimistic concurrency, and turn timers need a scheduler outside the request. It scales without a cluster but puts storage latency and conflict handling on every move.

**Akka.NET.** The same actor model, but an actor there is created, placed and stopped by the application: addressing a match by id across instances takes cluster sharding and passivation configured by hand. An Orleans grain is activated by its first call and placed by the runtime.

## Consequences

Easier:

- Match code is single-threaded by construction.
- The same code runs as one local silo and as several instances; nothing is rewritten to scale out.
- Timers and reminders come with the framework.
- A whole match, with timeouts and reconnects, is testable in-process with `TestCluster`.

Harder:

- Grains have rules of their own: no blocking calls and no long CPU work inside a grain call. A search-based bot has to run its simulations outside the grain's turn.
- Silos talk to each other directly, so the hosting platform must allow instance-to-instance traffic. That rules out Cloud Run for the game server (ADR 0003).
- Observers are best-effort and expire. The instance holding a socket has to renew its subscription, and a client that missed an event recovers with a snapshot, not by relying on delivery.
- A grain's in-memory state is gone when its silo dies. A running match survives that through its command log (ADR 0005).
