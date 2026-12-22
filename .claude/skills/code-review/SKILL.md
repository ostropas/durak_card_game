---
name: code-review
description: Review client, server and contract changes against this repo's rules (AGENTS.md), in the conversation or as comments on a GitHub pull request. Use after a feature, refactor, multi-file bug fix, new or changed LifetimeScope registration, a Durak.Contracts change, or any match host, endpoint or persistence change.
context: fork
agent: code-review
---

Review this target per `.agents/skills/code-review/SKILL.md`: $ARGUMENTS

No target given: the default scope in that file.

This stub replaces Claude Code's built-in `/code-review`. Edit the canonical file, not this one.
