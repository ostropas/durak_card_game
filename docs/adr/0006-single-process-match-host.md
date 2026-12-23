# 0006. One process holds every running match

- Status: accepted
- Date: 2026-12-22
- Supersedes: [ADR 0002](0002-orleans.md)

## Context

The server is authoritative (ADR 0001), so it holds the state of every running match: deck, hands, table, turn timers. Wherever that state lives, two things must be true:

- It lives in exactly one place for the length of the match.
- Commands against it are applied one at a time.

ADR 0002 added a third requirement: with more than one server instance, the players of one match may be connected to different instances and must still reach the match. It chose Microsoft Orleans to meet all three, and that choice set the hosting too: silos talk to each other, so the plan needed a cluster on GKE.

Before any grain was written, the third requirement was looked at again:

- Nothing in the project needs a second instance. A match is a few kilobytes of state and a few messages a minute, and the rules engine plays a whole game between two bots in well under a millisecond. The game is a demo with a handful of players at a time.
- Meeting the requirement has a price that is paid from the first match on: a membership store, traffic between instances and a host that allows it, serialization of everything that crosses a grain interface, observers to push events to sockets, and a failure mode for each of them.
- A cluster does not remove the need to rebuild a match. A grain's fields do not outlive a crashed silo, so the match comes back from its command log (ADR 0005) with or without Orleans.

## Decision

One ASP.NET Core process holds every running match in memory.

- Each match is one object, a match host. It owns a `DurakGame` and a mailbox, and a single loop reads the mailbox one item at a time: a player's command, an expired turn timer, a bot's move, a player connecting or leaving. Nothing else touches the game, so match code takes no locks.
- A registry finds a match by its id and a player's match by the player's id. A connection table finds a player's socket. Both are dictionaries in memory.
- A player has one live connection. A new one replaces the old.
- Timers come from `TimeProvider`, and the expiry of a match timer only posts an item to the mailbox.
- A bot holds a seat the way a player does: it is given the seat's view and posts commands. A bot that searches does so outside the loop.
- Messages to a player go through a bounded queue per connection with a single writer. A client that cannot keep up is disconnected and catches up from a snapshot when it returns.
- The matchmaker is one more object in the same process. Matching two players is a short step that awaits nothing, so a lock guards it instead of a mailbox.
- Match code lives in a library, `Durak.Matches`, that references the rules engine and no web types. Two calls are the only way in and out of it: "post this item to match X" and "send this message to player Y". The host process implements the second on top of its sockets.
- `Durak.Domain` is not affected: the match host calls the engine, and the engine knows nothing about hosts.

## Alternatives

**An Orleans cluster (ADR 0002).** It provides what several instances need: a call to a grain reaches the instance that holds it, and the runtime places and re-creates grains. It pays off with the second instance, which the project does not need, and it rules out a host that scales to zero (ADR 0003). It stays the first candidate for the day one process is not enough.

**Orleans with one silo in the same process.** Grain code written now would later scale out unchanged. With one silo there is nothing to route, while every Orleans concept is still there to configure, test and explain: membership, grain serialization, observers that are best-effort and expire, reminders. The mailbox loop gives the same guarantee, one command at a time, in code short enough to read in one sitting. No published account of Orleans running on Cloud Run was found.

**Stateless handlers with match state in PostgreSQL.** Every move becomes a read, a change and a write guarded by optimistic concurrency, and turn timers need a scheduler outside the process. It scales without any coordination but puts storage latency and conflict handling on every move.

**A managed game backend.** Nakama and Colyseus run server logic in Go, TypeScript or Lua, so the C# rules engine would be rewritten or run beside them as a separate service. Either way the server would stop being the project's own.

## Consequences

Easier:

- Match code is single-threaded by construction, with no framework rules on top.
- A whole match, with timeouts, reconnects and recovery, is tested in-process on `FakeTimeProvider`: no sockets, no cluster, no real waits.
- Nothing travels between instances, so the server fits a host that scales to zero (ADR 0003).
- No Redis. One process has nothing to share with another, and a leaderboard is a SQL query.

Harder:

- One process is both the ceiling and the single point of failure. When it stops, every match stops with it and comes back from its command log as its players reconnect (ADR 0005). Until that log is in a database, those matches are voided.
- A deploy replaces the process, so every deploy interrupts running matches for the length of a reconnect.
- Nothing but review and tests keeps the loop from blocking. A database write is awaited, and a search runs elsewhere and posts its result.
- Scaling out is a later piece of work, not a setting. The two calls above become calls routed between processes, which is what Orleans provides. That step gets its own ADR and a load test that shows the need.
- The host can briefly run two processes (ADR 0003). Each has its own registry and matchmaker; the unique key of the command log keeps one match from running in both (ADR 0005).
