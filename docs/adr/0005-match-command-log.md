# 0005. A running match is its seed and a command log

- Status: accepted; amended on 2026-12-22, 2026-12-28 and 2026-12-29 (see Amendments)
- Date: 2026-12-22

## Context

A match lives in the memory of one server process (ADR 0006). When that process stops, the deck, the hands and the turn timers are gone.

A stop is routine, not an accident. Cloud Run can stop an instance at any time with ten seconds' notice, and every deploy replaces the process (ADR 0003). Ten seconds is not enough to finish a match and there is no other process to hand it to, so a planned stop is handled exactly like a crash: only what was already written outside the process survives.

Two facts about the design make a cheap answer possible:

- `Durak.Domain` is deterministic. The same rules, seats, seed and commands always produce the same game.
- The seed is already stored with the match, and a record of the match is needed anyway for replays and dispute review.

## Decision

The durable form of a running match is its header and an append-only log of accepted commands. The game state itself is never stored.

- The header is written once, at the deal: match id, rules, rules version, seats and the shuffle seed.
- Every accepted command adds one row: match id, sequence number, seat and command. `(match_id, seq)` is unique. The sequence number is the match's state version: 0 for a new match, one more with every row (`docs/ARCHITECTURE.md` §5.5).
- A command is handled in this order: validate, append and wait for the write, apply in memory, send events. A player never sees a move that is not in the log.
- Moves the server makes are commands too: the move played for a seat whose turn time ran out and every bot move are logged like a player's. Recovery replays the log and never asks a bot or a timer to decide again.
- Recovery is lazy. When a player connects to a process that does not hold their unfinished match, the process creates the game from the header and executes the logged commands, discarding their events.
- Before a rebuilt match sends its first snapshot, the process appends a row of its own, a takeover, which changes nothing in the game. The row takes the next sequence number, so a process that still holds an older copy of the match fails its next append, drops the copy and tells its players to reconnect. The process that rebuilt a match last is the one that owns it.
- A rebuilt match starts with fresh turn time and a fresh reconnect window for every absent player. Deadlines are not stored: the players were cut off by the server, and a deadline on the wall clock would make them pay for it.
- Nothing wakes a match up. If its process stops while none of its players is connected, the match stands still until one of them returns.
- A match whose rules version differs from the running engine's is not replayed. It is voided. So is a match whose log the engine rejects, and one with a player who has moved on to another match, running or finished.
- If the append fails or takes too long, the command is not applied, the process drops its copy of the match and closes the connections of its players. They reconnect, and the match is rebuilt from the log.
- Rejected commands are not logged.
- A void match changes no rating and returns the stakes. Voiding takes the log over as well, so a process that still holds the match drops it.

## Alternatives

**Void the match.** Nothing to build beyond finding orphaned matches and returning stakes. Acceptable for local runs; in the cloud every deploy and every stopped instance would cost players their games.

**Store a snapshot of the state after every move.** One write per move as well, and recovery is a single read. It stores what can be computed, needs a serialized form of the whole state that has to stay compatible, and gives nothing for replays.

**Store a snapshot at trick boundaries.** Fewer writes, but a crash rolls the match back past moves the players have already seen.

**Store the turn deadlines and resume the clocks.** A match abandoned by everyone would then end by itself. It needs something to wake the match while no process holds it, and it charges players for time the server was down.

**An event-sourcing framework.** `JournaledGrain` was the candidate while a match was an Orleans grain. Two operations, append and read, do not need a framework.

## Consequences

Easier:

- A match survives a stop of its process without losing a move.
- A repeated command needs no bookkeeping of its own. A command names the state version it answers, and once it is applied the version has moved on (`docs/ARCHITECTURE.md` §5.5).
- Two processes can hold the same match for a while: after a deploy the previous revision still serves its open connections, while a player who reconnects lands on the new one (ADR 0003). The unique `(match_id, seq)` makes the second writer fail instead of forking the game, and the takeover row decides which of the two that is.
- Recovery has one property to test: a game rebuilt from its log after any number of moves equals the original.

Harder:

- Every move waits for a database write, and so does every timeout and every bot move. A database outage stops every match; it never forks or loses one.
- A change to the rules engine changes how old logs replay. Matches last minutes, so a deploy that changes the rules version voids the few in flight, and a deploy that does not change it lets them continue. Replays do not read this log: they use the event log written when the match ends.
- A match nobody returns to stays unfinished in the database.
- The log and the seed reveal every hidden card. Only the server reads these tables.

## Amendments

2026-12-22, after ADR 0006 replaced the Orleans grain with a match host inside one process and ADR 0003 chose Cloud Run:

- A planned stop is no longer "the easy case". The first version assumed a grain could hand its state over; a stop is now treated as a crash.
- A log row no longer holds a `CorrelationId` or the deadline of the next turn. Commands are bound to the state version instead of being deduplicated by id, and a rebuilt match gets fresh turn time.
- Recovery is lazy, started by a returning player. The first version woke each running match with an Orleans reminder so that an abandoned match would still end.
- A change of the rules version voids the matches in flight. The first version let them finish on the version they started with, which a deploy that replaces the process cannot do.
- Added: what a failed append and a database outage mean, and the takeover row that settles which process owns a match when two hold it.

2026-12-28, when the log was built:

- A failed append drops the match instead of answering its sender with an error. A write that timed out may have reached the database all the same, so the process no longer knows whether the command is in the log; the log does. The price is that a short database failure shows as a reconnect.
- A row names the seat instead of the player: a bot has no player id that outlives its process.
- The header is written at the deal. A match that loses its process before that has nothing to keep, and its players look for a new one.

2026-12-28, when recovery was built:

- A match is rebuilt while its player signs in, before `Welcome`, which names the match. A process that cannot read the log refuses the sign-in, and the client tries again: a player let in without their match could start another one.
- A takeover is a row without a seat and a command.
- Two more reasons to void a match: its log does not replay, which would otherwise keep its players from ever signing in, and a player who has moved on to another match. Without the second one, a player could be pulled back into a match older than the one they have just finished.
- The migration that introduces recovery voids the unfinished matches older than an hour. A younger one may still be running in the previous revision.

2026-12-29, when a player could take a card back for coins:

- A row can now cost something. The row of a take-back, its `reward_grants` row and the wallet change are one transaction. The sequence number guards the charge as it guards the move: a process that has lost the match, or a repeated write, fails on `(match_id, seq)` and charges nothing.
- A take-back that is not paid for is a rejected command, so it is not logged.
- `RulesVersion` stays: a match without take-backs replays as it did before them.
- Voiding a match does not return the price of its take-backs. A stake is returned because the match it was put on did not count; a take-back was used at once.

2026-12-29, when tables got stakes:

- The header row also holds the table, the entry and the prize, and the entries are charged in its transaction. A match exists in the database exactly when its players have paid for it, so a deal that failed or timed out needs no compensation: either both were written, and the match is rebuilt for its players, or neither was.
- A player whose coins no longer cover the entry fails the deal like any other failed write. The database is not left with a match that one side has not paid for, and the players look for a new one.
- Voiding returns the entries in the transaction that sets `ended_at`, and only if it was unset. A result that is stored at the same moment therefore wins or loses as a whole: a match is paid out or refunded, never both.
- The unfinished matches from before the tables belong to the free table, so voiding one returns nothing.
