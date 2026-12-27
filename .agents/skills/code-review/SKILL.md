---
name: code-review
description: Review client, server and contract changes in this repo against AGENTS.md, in the conversation or as comments on a GitHub pull request. Use after a feature, refactor, multi-file bug fix, new or changed LifetimeScope registration, a Durak.Contracts change, or any match host, endpoint or persistence change.
---

Review the change against the repo's rules and report rule violations and real defects only. Advice a competent Unity or .NET developer already follows is noise.

## Scope
- Review what you were given: a diff, a PR (number or URL), a branch. By default: the uncommitted changes (staged, unstaged and untracked) plus the branch's commits since its merge base with `origin/main`. Without an `origin` remote, use the local `main`; on `main` itself, review only the uncommitted changes against `HEAD`
- Diff against the merge base (`git diff origin/main...HEAD`), never against the tip of `main`. Untracked files are not in `git diff`: list them with `git status --short --untracked-files=all` and read them
- For a PR, read it without checking it out (`gh pr diff <N>`, `git fetch origin pull/<N>/head`, then `git show FETCH_HEAD:<path>`). Never check out or switch branches: the working tree may hold work in progress
- For a PR, read `AGENTS.md` from the base branch, so a PR can't relax the rules it is reviewed against
- Read each changed file in full. Before calling something inconsistent, read a similar existing file
- Untouched pre-existing code is out of scope. Skip generated files: EF Core migration designers and snapshots, MessagePack generated resolvers, Unity `.meta` files
- Read-only: never edit files, build, or run Unity. You may run `dotnet build` or `dotnet test` on the server to confirm a finding

## Check
Every rule is a check. Walk them section by section:
- `AGENTS.md`: every section except Tool Bindings
- `docs/ARCHITECTURE.md`: does the change match the documented design (scopes, protocol, ownership of data)? If the design moved, is the doc updated in the same change?
- Correctness: null paths, edge cases, lifetimes, cancellation, concurrency, plain bugs

Areas that need extra care:
- **Lifetimes (client):** a subscription not tied to a scope or a closing panel; a Root singleton capturing a child-scope object; a static SDK event handler never removed; a UniTask operation without the scope's token
- **Scopes (client):** a registration in a wider scope than it needs; MainMenu or Gameplay code reaching into the other through Root
- **Thin client:** game rules, reward amounts or legality checks computed on the client
- **Authority (server):** a client value trusted beyond intent; a command applied without validation; another player's cards in a per-player message
- **Match loop:** a blocking call or long CPU work inside the loop; match state touched from outside the loop; a timer callback that does more than post to the mailbox; a stale command applied; an event sent before its command is in the log
- **Idempotency:** a wallet change (an entry, a prize, a refund, a daily reward) or a match result that double-applies when retried or re-run after a crash halfway through
- **Contracts:** a reused or reordered MessagePack key, a reordered enum, a breaking change without a `ProtocolVersion` bump
- **Speculative code:** an interface with none of the reasons `AGENTS.md` lists; handling for a state no caller reaches; an `Infrastructure`, `UI` or `Editor` type no feature uses

## Evidence
A finding that only sounds right is worthless. For each one, find the input or state that reaches the problem.
- **Verified:** you point at the line and show a concrete path that reaches it, or it breaks a rule outright
- **Suspected:** plausible, but you couldn't show the path. Say what would confirm it

Only verified findings can be Critical or Major.

## Severity and Action
Severity:
- **Critical:** correctness bug, leaked hidden information, double or lost grant, data loss, security issue, a change that breaks shipped clients
- **Major:** a defect or rule violation that should block merge
- **Minor:** worth fixing, not blocking

Action:
- **Fix:** verified Critical or Major; must change before merge
- **Consider:** Minor, or suspected; the author decides
- **Noted:** no change needed in this change (e.g. an existing issue the diff makes more visible)

Fixed severities:
- Another player's cards reachable in a message to a player: **Critical**
- A wallet change or a match result that is not idempotent: **Critical**
- A MessagePack key reused or reordered, or a serialized enum reordered: **Critical**
- A schema change without an EF Core migration: **Major**
- A subscription with no owner that disposes it: **Major**
- Game rules on the client: **Major**
- A blocking call inside a match loop, or match state touched from outside it: **Major**
- A registration in a wider scope than it needs: **Minor**
- Speculative code: **Minor**, Consider. The fix is deletion, never more handling
- A comment outside the AGENTS.md list in a changed method: **Minor**, one per file at most, naming what replaces it (a rename, an extracted method, an assert, a test). Never suggest adding a comment
- A test that cannot fail, or one that asserts a value nothing set: **Major**. Naming, structure and coverage gaps: **Minor**

## Report
A review of a PR is posted to that PR, and the conversation gets its summary. Any other target is reported in the conversation only. A suspected finding says "Suspected:" right after its label.

**In the conversation:** no praise, no recap of the diff. Findings most severe first, one line each:

`**<Severity> · <Action>** path:line — [Suspected:] the problem. Trigger: what reaches it. Fix: the concrete change.`

**On a PR:** one review comment per finding on the line it concerns: label, the problem in one sentence, what reaches it, the concrete fix. Findings with no line (a missing migration, a removed line) and Noted items go in the review summary. The summary is posted on every review, even with no findings: the head commit reviewed (short SHA), counts by label (e.g. "1 Major · Fix, 2 Minor · Consider"), then the findings with no line, then Noted items. On a repeat review of the same PR, read the earlier review comments first: a finding that is still open is listed in the summary as still open, not posted again, and the summary says which earlier findings the new commits resolved.

Both forms end with one line, **Cleared:**, naming the risky areas you checked and why they are safe (e.g. "per-player view built with GetViewFor; grant keyed by match id"). No findings: say so, plus the Cleared line.
