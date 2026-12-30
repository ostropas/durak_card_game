# Durak Online

[![server](https://github.com/ostropas/durak_card_game/actions/workflows/server.yml/badge.svg)](https://github.com/ostropas/durak_card_game/actions/workflows/server.yml)

Server-authoritative multiplayer Durak for Android: a thin Unity client and a .NET game server on Google Cloud, with Firebase.

> Work in progress. A 1v1 match against a player or a bot runs through the server on Google Cloud, at a table with an entry and a prize from the server's catalog. The player's rating and coins are kept there, and a match in progress survives a restart of the server. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) has the design, what is built so far and the roadmap.

## Repository Layout

| Path | Contents |
|---|---|
| `client/` | Unity 6 project (Android) |
| `server/` | .NET 10 solution: host, rules engine, bots, persistence, tests |
| `shared/Durak.Contracts/` | Protocol messages shared by client and server; a UPM package for Unity, compiled into `server/src/Durak.Contracts` for .NET |
| `tools/` | Console runner where two bots play a game |
| `docs/` | Architecture and ADRs |

## Getting Started

Server (needs Docker, for PostgreSQL in the tests and in local runs):

```bash
dotnet build server/Durak.slnx && dotnet test server/Durak.slnx
```

```bash
docker compose up -d
```

```bash
dotnet run --project server/src/Durak.Server
```

Two bots play a game in the console; `--seed <hex>` replays one:

```bash
dotnet run --project tools/Durak.BotRunner
```

Client: open `client/` in Unity Hub with the editor version from `client/ProjectSettings/ProjectVersion.txt`.

## AI-Assisted Development

Rules for AI agents live in [AGENTS.md](AGENTS.md). Every non-trivial change goes through a code-review agent that checks it against those rules (`.agents/skills/code-review/SKILL.md`). On a pull request, a second model (Gemini, `.github/workflows/ai-review.yml`) reviews the diff against the same rules and leaves one comment, updated on every push.
