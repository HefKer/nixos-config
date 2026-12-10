# AGENTS.md

## Rules

- **Never apply changes to the running system.** No `nixos-rebuild`, `home-manager switch`, `nix-collect-garbage`, or writes to `/etc/nixos`. Propose and explain; let the user run it. They run root commands in their own fish terminal, since Claude Code's `!` prefix has no tty for sudo: ask for output as `… > ~/out.txt 2>&1`, then read the file. Moving a file Home Manager doesn't manage out of a link's way (`scripts/link-drift` lists them) into a dated backup is fine. Evaluating and building into the store is fine: `nix flake check`, `nix flake update`, `nix eval`, `nix build --no-link`.
- **Explain every change in chat**: open with a one-line summary, then what each change does, why, and which NixOS concept. Goal is the user understands the config, not just that it works.
- **Verify** with `scripts/check` (`nix flake check` shortened to its tail, keeping nix's exit code), after a full `git add` of new files: the flake sees only tracked files, and the pre-commit hook reads a `git add -N` entry as empty; a change meant to leave what gets built untouched (a move, rename or split) also runs `scripts/same-system [base-rev]`. Review against `CODING_STANDARDS.md`.
- **Commit small sets of changes straight to `main`.** Branch for anything larger. Other sessions share the main checkout, so commit only the paths you edited: `git commit -m … -- <paths>`.
- **The repo is public; features are shared through `README.md`'s Worth stealing list.** A commit that adds something reusable adds its entry in the same commit, in the existing entries' format with the anchor, linking only the file, since the commit has no hash yet.

## Agent skills

### Issue tracker

Issues live in the **separate private repo `HefKer/nixos-issues`**, so every `gh` command
needs `--repo HefKer/nixos-issues`, homelab included.
See `docs/agents/issue-tracker.md`.

### Triage labels

The five canonical roles, under their canonical names. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

## More

See `README.md` for repo layout.

`dots/` holds the dotfiles: read `dots/AGENTS.md` before changing anything under it.

Work on a dots package from outside its directory doesn't load its instructions, so read them first: `dots/herdr/AGENTS.md` for herdr servers, sessions and `pkgs/herdr-*`; `dots/niri/AGENTS.md` for `niri msg` and DankMaterialShell; `dots/qutebrowser/AGENTS.md` for `qute-sandbox`.

`docs/research/` is gitignored notes living only in the main checkout: from any worktree, read and write `/home/hefker/nixos/docs/research/`, and keep it out of commits.

`.scratch/notes/` is the one live part of `.scratch/`: gitignored reference notes (household facts, hardware models) living only in the main checkout. Read `/home/hefker/nixos/.scratch/notes/` before asking the user a fact, and keep it out of commits.

Local packages build with `nix build .#<name> --no-link`, `<name>` being its `pkgs/` entry; one needing module arguments is listed with the reason in `lib/packages.nix`, built only through its module.

A generated `/etc` file a host would install: `scripts/etc-file <path> [host]` builds the host and prints it (`--help`).

Sharing a Worth stealing entry (links for a friend): `scripts/share-links <anchor>` prints its GitHub URLs and flags what isn't pushed yet (`--help`).

`reference/` is a friend's config kept for inspiration, gitignored and not part of the flake: don't wire it into the build.

Commit X is live when `git merge-base --is-ancestor X <rev>` succeeds, `<rev>` being `nixos-version --configuration-revision` minus any `-dirty` suffix (a build from uncommitted changes). For the lenovo, get `<rev>` through `scripts/on-lenovo`, which runs any bash there (`--help`); when ssh to another host is blocked, ask the user to run `nixos-version --configuration-revision` there.

Each drive's SMART data, refreshed daily by root, is world-readable at `/var/lib/smart-status/<dev>.json` (`smartctl -j -a`).

On the desktop, `~/Phone` is the phone's photos, screenshots and recordings (Syncthing folder `Phone Images`), and `/games` is the games drive (`hosts/desktop/disks.nix`): the Steam library at `/games/steam`, Bottles at `/games/bottles`.

A per-app runtime tweak (an env var, a PipeWire rule) is done once the running process shows it: read the app's wrapper and `/proc/<pid>/environ` before committing, since a wrapper can override it (osu! runs in bwrap and sets its own `PIPEWIRE_LATENCY`).
