---
name: batch
description: Implement every open ready-for-agent tracker issue with subagents, onto one integration branch the user merges into main.
disable-model-invocation: true
---

# batch

You coordinate; implementer subagents write the code, each running `/implement-ticket` on one issue. Everything lands on one **integration branch** that the user merges into main, which closes each issue through its `Closes` commit. $ARGUMENTS

`R` is `/home/hefker/nixos`. Run git as `git -C <path> …`, and anything that needs a cwd (`nix flake check`, `scripts/*`) in a subshell, `(cd <worktree> && …)`: a bare `cd` into a worktree you later remove breaks the shell.

## Setup

1. `git -C R status` is clean and on main; otherwise stop and report.
2. Queue: the **List in full** command in `docs/agents/issue-tracker.md` with `--label ready-for-agent` and `--json number,title,labels` (bodies come later), keeping only issues with no `capture` label (untriaged) and no `wayfinder:*` label (map work, resolved by comment, not commit; each goes in the report as skipped). Drop any already on main (`git -C R log main -P --grep 'nixos-issues#N\b'`). Read the rest with the **Read** command.
3. Order by blockers, read from `gh api repos/HefKer/nixos-issues/issues/N/dependencies/blocked_by`, then by number. An issue blocked by an open one outside the queue waits; it goes in the report.
4. Create the integration branch `agent-batch-<YYYY-MM-DD>` from main in worktree `R/.claude/worktrees/agent-batch`. The user's checkout stays on main.

## Per issue

One implementer subagent per issue, in worktree `R/.claude/worktrees/agent-N` on branch `agent-N`, started from the integration tip. Issues that don't interfere (no blocker between them, no file likely touched by both; `flake.nix`, `flake.lock` and a shared host file count as touched by both) run in the background, **at most two at once**: each `nix flake check` evaluates every host. The rest wait until what they depend on is merged, then start from the new tip.

Size each issue when reading it, and pass the size as the Agent tool's `model`:

- **small** (`sonnet`): one package or module, acceptance criteria that name the change, no design choice left open (a bind, a window rule, a flag)
- **large** (`opus`): anything else, such as a new module or service, several hosts, an ADR in play, or a choice the ticket leaves to the implementer

A small issue that fails runs once more as large, from a fresh worktree, before it counts as failed. The table in the report gives each issue's size.

Brief with pointers, not copies: issue number, worktree absolute path, start commit. The implementer loads `/implement-ticket` with the Skill tool, passing the number and these overrides:

- step 2: work in the given worktree, on its branch; create none
- step 3: `scripts/same-system <start commit>`, not `main`, since the start commit already holds other issues
- step 1: where the ticket contradicts an ADR, stop and report the conflict instead of asking
- step 5: `/code-review` from the start commit, on every diff: a one-line change gets a one-line review
- step 6: no merge; report extremely concisely: commit hashes, what changed, `nix flake check` and `same-system` per host, decisions for the user (underspecified points settled with the sensible default), and the steps needing root, a reboot or the user's eyes
- saves work in progress by committing on its branch; `git stash` is shared across worktrees
- loads `/writing-for-agents` before editing `AGENTS.md`, `CLAUDE.md` or any skill

Between reports, wait for the task notification without writing anything.

## Merging

After each report, in the integration worktree:

1. The report names its `/code-review` outcome, `git -C R merge-base --is-ancestor <start commit> agent-N` succeeds and `git -C R rev-list --merges <start commit>..agent-N` is empty (an amend after a rejected commit rewrites the start commit); a report failing any of these goes back to its implementer with SendMessage.
2. `git -C <integration> merge --no-ff agent-N -m "Merge agent-N (HefKer/nixos-issues#N)"` (conflicts: `/resolving-merge-conflicts`).
3. `nix flake check`: green. `scripts/same-system main` differs only where the merged issues said they would.
4. Green: remove its worktree and `git -C R branch -D agent-N` (`-d` checks against main, which lacks the merge), then start the issues that waited on it. Red: `git -C <integration> reset --hard HEAD~1` drops the merge; the issue has failed.

A failed issue stays unmerged and open, gets a comment saying why (**Comment** command), and the batch moves on.

## End

Done when every queued issue is merged or has its failure comment. Report:

- a table: issue, size, commits, decisions and deviations, steps needing root, a reboot or the user's eyes
- the integration tip's `same-system main` verdict per host
- skipped, waiting and failed issues, and why
- `scripts/link-drift` output from the integration worktree, if any merged issue changed the link set, each path with the `mv` that clears it
- the merge command (`git -C R merge --no-ff agent-batch-<date>`) and the integration worktree to remove after
