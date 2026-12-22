# Durak Online

[![server](https://github.com/ostropas/durak_card_game/actions/workflows/server.yml/badge.svg)](https://github.com/ostropas/durak_card_game/actions/workflows/server.yml)

Server-authoritative multiplayer Durak: a thin Unity client for Android, a .NET/Orleans backend on Google Cloud, Firebase, live-ops tournaments and chat.

> Work in progress. The design is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Repository Layout

| Path | Contents |
|---|---|
| `client/` | Unity 6 project (Android) |
| `server/` | .NET 10 solution: host, rules engine, bots, grains, persistence, tests |
| `shared/Durak.Contracts/` | Protocol messages shared by client and server; a UPM package for Unity, compiled into `server/src/Durak.Contracts` for .NET |
| `tools/` | Console runner where two bots play a game |
| `docs/` | Architecture and ADRs |

## Getting Started

Server:

```bash
dotnet build server/Durak.slnx && dotnet test server/Durak.slnx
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

Rules for AI agents live in [AGENTS.md](AGENTS.md). Every non-trivial change goes through a code-review agent that checks it against those rules (`.agents/skills/code-review/SKILL.md`).
