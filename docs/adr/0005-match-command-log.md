# 0005. A running match is its seed and a command log

- Status: accepted
- Date: 2026-12-22

## Context

A match lives in the memory of one `MatchGrain` (ADR 0002). When the silo that holds it dies, the deck, the hands and the turn timer are gone, and ADR 0002 left open how the match continues.

A planned shutdown is the easy case: the grain is told in advance and can hand its state over. A crash gives no warning, so only what was already written outside the process survives.

Two facts about the design make a cheap answer possible:

- `Durak.Domain` is deterministic. The same rules, seats, seed and commands always produce the same game.
- The seed is already stored with the match, and a record of the match is needed anyway for replays and dispute review.

## Decision

The durable form of a running match is its header and an append-only log of accepted commands. The game state itself is never stored.

- The header is written once: match id, rules, rules version, seats and the shuffle seed.
- Every accepted command adds one row: match id, sequence number, player, command, `CorrelationId` and the deadline of the next turn. `(match_id, seq)` is unique.
- A command is handled in this order: validate, append and wait for the write, apply in memory, send events. A player never sees a move that is not in the log.
- Moves the server makes are commands too: the automatic take when a turn timer expires and every bot move are logged like a player's. Recovery replays the log and never asks a bot or a timer to decide again.
- A grain that activates for a match with a log rebuilds the game by creating it from the header and executing the commands, discarding the events. It then starts the turn timer for what is left of the stored deadline and serves snapshots to reconnecting clients.
- A reminder per running match wakes its grain if no client call does, so a match abandoned by both players still ends.
- Rejected commands are not logged.

Until the server has a database, a match that loses its silo is voided: no rating change, stakes returned.

## Alternatives

**Void the match.** Nothing to build beyond finding orphaned matches and returning stakes. Acceptable for one local silo; in the cloud every rolling update or crash would cost players their games.

**Store a snapshot of the state after every move.** One write per move as well, and recovery is a single read. It stores what can be computed, needs a serialized form of the whole state that has to stay compatible, and gives nothing for replays.

**Store a snapshot at trick boundaries.** Fewer writes, but a crash rolls the match back past moves the players have already seen.

**`JournaledGrain` from Orleans.** The same idea with the framework's event-sourcing model and providers. One grain type with two operations, append and read, does not need it.

## Consequences

Easier:

- A match survives a crash without losing a move.
- A repeated command is recognised after recovery, because the `CorrelationId`s are in the log.
- If a network split activates one match on two silos, the unique `(match_id, seq)` makes the second writer fail instead of forking the game.
- Recovery has one property to test: a game rebuilt from its log after any number of moves equals the original.

Harder:

- Every move waits for a database write.
- A change to the rules engine changes how old logs replay. Running matches last minutes, so a deployment can let them finish on the version they started with; the stored rules version says which one that is. Replays do not read this log: they use the event log written when the match ends.
- The log and the seed reveal every hidden card. Only the server reads these tables.
