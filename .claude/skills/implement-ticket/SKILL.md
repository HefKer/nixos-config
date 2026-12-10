---
name: implement-ticket
description: "Implement one HefKer/nixos-issues ticket on a new branch, verified and reviewed, ready to merge."
---

Implement ticket `$ARGUMENTS` from `HefKer/nixos-issues`. Instructions the user gives alongside
the number (merge, close the issue, skip review) override the matching step below.

1. **Read the ticket** with
   `gh issue view <n> --repo HefKer/nixos-issues --json title,body,labels,comments --jq '.title, ([.labels[].name] | join(", ")), .body, (.comments[].body)'`
   (the **Read** command of `docs/agents/issue-tracker.md`), then the
   ADRs and `GLOSSARY.md` terms it names as its authority, plus every ADR in `docs/adr/`
   covering the files or subsystem it touches. Where the ticket contradicts an ADR, stop and
   ask the user which wins before coding. Done when you can write its acceptance criteria as a
   checklist, and know whether the ticket is **neutral** (moves, renames, splits: nothing built
   should change) or names the build differences it wants.
2. **Branch in a new worktree** off `main`:
   `git worktree add -b <type>/<slug> /home/hefker/nixos/.claude/worktrees/<slug> main`, and work only there.
3. **Commit in chunks**, one reviewable step each, loading `/writing-for-agents` before editing
   `AGENTS.md`, `CLAUDE.md` or a skill, the message ending
   `(HefKer/nixos-issues#<n>)`, except the chunk that meets the last acceptance criterion, which
   ends `Closes HefKer/nixos-issues#<n>` (one per ticket the branch finishes): GitHub closes the
   ticket when that commit lands on `main`, whichever way it is merged. A chunk is done when
   `scripts/check` passes and `scripts/same-system main` shows either `identical`/a reorder
   with matching lists (neutral tickets) or only the differences the ticket names. Run `git add`
   on new files first, since the flake can't see untracked files.
4. **Check acceptance**: every criterion from step 1 ticked off by a command whose output you
   keep for the hand-back.
5. **Review** with `/code-review` from `main`. Fix every blocking finding in a new commit and
   re-run the step-3 checks on it.
6. **Hand back**: the branch and its commits, each acceptance criterion with its evidence, the
   `same-system` result per host, the review outcome, and only the steps that need root, a
   reboot, or the user's hands or eyes (`nixos-rebuild switch`, judging a sound). Once the user
   says the switch is done, run the remaining checks yourself. When the branch changes the link set, run
   `scripts/link-drift` from the worktree and list each path it reports with the `mv` that
   clears it. Leave the merge to the user unless they asked you to merge; then run
   `git merge --no-ff <branch>`.
