# Issue tracker: GitHub, in a separate private repo

Code is public in `HefKer/nixos-config`. Issues are private in **`HefKer/nixos-issues`**, a
repo that holds no code — only its issue tracker. Use the `gh` CLI for all operations.

The config is public as a portfolio piece and to share modules with friends; the backlog is
private because it describes machines, a home network, and their attack surface. The split
keeps both without a second copy of the code to keep in sync.

## Every command names the repo

`gh` infers the repo from `git remote -v`, which resolves to `nixos-config` — the wrong one.
Pass `--repo HefKer/nixos-issues` on every invocation. Exporting `GH_REPO` does not help:
each shell command runs in a fresh shell, so the variable is gone by the next call.

## Conventions

- **Create**: `gh issue create --repo HefKer/nixos-issues --title "..." --body-file -` (heredoc into stdin for multi-line bodies)
- **Read**: `gh issue view <n> --repo HefKer/nixos-issues --json title,body,labels,comments --jq '.title, ([.labels[].name] | join(", ")), .body, (.comments[].body)'` (piped, `--comments` prints only the comments, without the body)
- **Read images**: `backlog fetch <n> <dir>`, `<dir>` in the session scratchpad, downloads every screenshot embedded in issue `<n>` (they live in the private `HefKer/backlog-attachments`, so plain URLs 404) and prints the paths to Read
- **List**: `backlog triage-list`, one line per open issue (number, labels, age, comment count, title, start of the body), with repeatable `--label` filters; the tracker is the working directory's project, so from outside the repo add `--project nixos`
- **List in full**, when the bodies are needed: `gh issue list --repo HefKer/nixos-issues --state open --json number,title,body,labels,comments --jq '[.[] | {number, title, body, labels: [.labels[].name], comments: [.comments[].body]}]'`, with `--label` / `--state` / `--milestone` filters
- **Search**: `gh issue list --repo HefKer/nixos-issues --state all --search "<words>"`, run before diagnosing a symptom from scratch, since an existing issue may already hold its triage plan
- **Comment**: `gh issue comment <n> --repo HefKer/nixos-issues --body "..."`
- **Label**: `gh issue edit <n> --repo HefKer/nixos-issues --add-label "..."` / `--remove-label "..."`
- **Close**: `gh issue close <n> --repo HefKer/nixos-issues --comment "..."`

A bulk relabel is yours to decide: apply the labels, then report a handful of spot-checks
for the user to sample.

Dotfiles work (anything under `dots/`) carries the **`dots`** label, added at creation
with `--label dots`; `--label dots` on **List** narrows to it.

One **milestone** per effort, named for the effort (`hm-dotfiles`, `config-cleanup`). It
replaces the `.scratch/<feature>/` directory as the grouping unit and gives the effort a
visible finish line.

## Linking issues to the code

A commit or PR in `nixos-config` that writes `HefKer/nixos-issues#12` leaves a backlink in
that issue's timeline. A commit that writes `Closes HefKer/nixos-issues#12` (or
`Fixes`/`Resolves`, any tense) closes that issue when it lands on `main`: GitHub's closing
keywords cross repositories when the reference is fully qualified, so a bare `Closes #12`
closes nothing. Use the keyword only in the commit that finishes the
issue; a bare `HefKer/nixos-issues#12` is a mention and closes nothing. To close one
without a commit, use `gh issue close`.

The backlink renders as a dead reference to anyone without access to the private repo, so a
public commit message can carry the issue number without leaking its contents.

## No efforts stay local

Every effort lives in `HefKer/nixos-issues`, the homelab included (migrated 2026-11-07,
milestone `homelab`, map `#88`). `.scratch/` holds no tickets, only throwaway scripts and
logs, so it is never a place to look for work.

The exception is `.scratch/notes/`: live reference notes (household facts, exact hardware
models) recorded nowhere else. It is gitignored and lives only in the main checkout, so from
any worktree read `/home/hefker/nixos/.scratch/notes/` (`homelab.md` for the homelab) before
asking the user a fact, and keep it out of commits.

The homelab was once kept local so its notes stayed readable while the homelab was down.
That only bites a tracker hosted *on* the homelab; GitHub stays reachable over phone data.
If the tracker ever moves to a self-hosted Forgejo, the argument returns — see ADR-0002.

The pre-migration markdown originals are frozen in the git tree of `HefKer/nixos-issues`
itself, under `.archive/`, with the file-to-issue mapping in `.archive/README.md`. Nothing
reads them.

## When a skill says "publish to the issue tracker"

Create a GitHub issue in `HefKer/nixos-issues`.

## When a skill says "fetch the relevant ticket"

Run the **Read** command under Conventions.

## Pull requests as a triage surface

**PRs as a request surface: no.** _(Set to `yes` if this repo treats external PRs as feature
requests; `/triage` reads this flag.)_ PRs land on the public code repo, which has no issue
tracker, so the surfaces are disjoint by construction.

## Wayfinding operations

Used by `/wayfinder`. The **map** is one issue; each ticket is a **child** issue.

- **Map**: an issue labelled `wayfinder:map`, holding the Notes / Decisions-so-far / Fog body.
- **Child ticket**: a GitHub sub-issue of the map —
  `gh api --method POST repos/HefKer/nixos-issues/issues/<map>/sub_issues -F sub_issue_id=<child-db-id>`.
  Label it `wayfinder:<type>` (`research` / `prototype` / `grilling` / `task`).
- **Database ids**: the dependency and sub-issue endpoints take an issue's numeric **database
  id**, not its `#number` and not its `node_id`. Fetch it with
  `gh api repos/HefKer/nixos-issues/issues/<n> --jq .id`.
- **Blocking**: native issue dependencies, visible in the UI —
  `gh api --method POST repos/HefKer/nixos-issues/issues/<child>/dependencies/blocked_by -F issue_id=<blocker-db-id>`.
  A ticket is unblocked when every blocker is closed.
- **Reading edges back**: `gh api repos/HefKer/nixos-issues/issues/<n>/dependencies/blocked_by`
  is authoritative and immediate. The `issue_dependencies_summary.blocked_by` count on the
  issue object lags a write by a few seconds, so read the dependencies endpoint when acting
  on an edge you just created.
- **Frontier query**: list the map's open sub-issues, drop any with an open blocker or an
  assignee; first in map order wins.
- **Claim**: `gh issue edit <n> --repo HefKer/nixos-issues --add-assignee @me`, the session's
  first write.
- **Resolve**: comment the answer, close the issue, then append a context pointer (gist +
  link) to the map's Decisions-so-far.
- **Research tickets**: findings go to `/home/hefker/nixos/docs/research/<name>.md`, with no
  branch and no push, and the agent given the ticket does the reading itself rather than
  spawning another agent. This overrides what the wayfinder and research skills say about
  branches, pushing and background agents.
- **Grilling**: gloss any term in a question that the user hasn't used themselves.
- **nixpkgs source**: `nix eval --raw .#nixosConfigurations.desktop.pkgs.path` prints the
  store path of the nixpkgs the config builds from; read module sources and option
  definitions there.
- **Agent briefs**: before working from a ticket's Agent Brief, check its claims about the
  repo against the current tree, and say in the hand-back which no longer held.
