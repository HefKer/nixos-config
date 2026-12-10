# AGENTS.md

Rules for the dotfiles under `dots/`, on top of the root `AGENTS.md`. Paths here are relative to `dots/` unless they say otherwise.

- App config read from `$XDG_CONFIG_HOME` belongs here, even when the package itself is Nix-installed: NixOS installs the package, the link set (`homes/modules/dotfiles.nix` at the repo root) places files into `$HOME`, and this directory holds their content. The links are out-of-store symlinks, so an edit applies without a rebuild; keep them that way (root `docs/adr/0001-dotfiles-wired-by-home-manager-as-out-of-store-symlinks.md`). Generate config in Nix only when it must reference something only Nix knows, like a store path.
- A new package needs an entry in the link set, the same link in the dotfiles check's expected set for each host (root `checks/default.nix`), one rebuild, and a row in `README.md`'s Packages table; a file here that no entry names is linked nowhere. Home-manager places every link, and a `stow`ed one collides with it.
- A reusable feature here takes its **Worth stealing** entry in its package's `README.md`, under the root rule for such entries.
- Before taking a screenshot, read `README.md`'s Screenshots section: it keeps browsing history, bookmarks and sessions out of the image.
- A script in `scripts/` stays one file with no dependencies beyond what is installed and no tests; root `docs/adr/0010-where-new-software-goes.md` decides when software goes elsewhere.
- Binds: before proposing, adding or changing a bind in any scope, read root `docs/agents/binds.md`.
- Each package with its own conventions keeps them in an `AGENTS.md` at its root, which loads when you read a file there. Work on a package from outside its directory reads that file first:
  - `scripts/herdr-*`, root `pkgs/herdr-*`, or starting, stopping or reaching a herdr server or session: `herdr/AGENTS.md`.
  - `DankMaterialShell/` or its shell settings, or running `niri msg`: `niri/AGENTS.md`.
  - Running `scripts/qute-sandbox`: `qutebrowser/AGENTS.md`.
- `reference/` holds clones of other people's dotfiles, kept to read for ideas: gitignored, never linked, read-only.
