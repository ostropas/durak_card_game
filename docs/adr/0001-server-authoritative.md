# 0001. Server-authoritative game logic and a thin client

- Status: accepted
- Date: 2026-12-21

## Context

Durak is a hidden-information game: each player knows their own hand and nothing about the others'. The project adds rating, a coin economy and tournaments on top, so the outcome of a match is worth something.

The client ships as an APK. Anyone can decompile it, patch it or replace it with a script that speaks the protocol. Whatever the client knows, the player can read; whatever the client decides, the player can change.

## Decision

The rules of the game run only on the server.

- `Durak.Domain` holds the rules engine and is not shipped in the client. The only code shared by both sides is `Durak.Contracts`.
- The client sends intents ("beat 7♥ with Q♥"). The server validates each one against the match state (whose turn, card in hand, does it beat), applies it and sends the resulting events to every player.
- A message to a player carries only that player's cards. Opponents appear as card counts. The per-player view is built by the engine (`DurakGame.GetViewFor`), not by filtering a full state on the way out.
- Along with the state the server sends `AvailableActions`. The client uses that list to highlight what can be played and has no rules of its own.
- The server shuffles with a cryptographic RNG and stores the seed with the match.
- Outcomes, rewards and balances are decided on the server. The client displays them.

## Alternatives

**The client decides and the server relays or checks afterwards.** For the moves to be decided on a client, some client has to know the hands the others must not see. A check after the fact finds a cheat once the match is already spoiled.

**The same rules library on both sides, with the client predicting the result.** Prediction pays off when the player would otherwise wait for every frame of movement. Durak is turn-based: one round trip per move is hidden by the card animation. The cost would be the rules in the APK, two copies that must stay in step across client versions, and a standing temptation to trust what the client computed.

## Consequences

Easier:

- There is nothing to cheat with on the client: it holds no hidden card and no rule to patch.
- The rules have one implementation, covered by plain .NET tests without Unity.
- A rule fix ships with a server deploy. The client needs a release only when the protocol changes.
- Bots, replays and dispute review run on the same engine as live matches.

Harder:

- Every move costs a round trip, and the client shows its result only after the server's event. The client must keep the visuals in order while events arrive faster than animations play (`docs/ARCHITECTURE.md` §4.5).
- There is no offline play. A match needs a connection, so reconnecting into a running match is part of the core design, not an extra.
- The server pays compute and memory for every match.
- The client cannot tell a legal move by itself. A mistake in `AvailableActions` shows up as cards the player can't play, so that list needs its own tests.
