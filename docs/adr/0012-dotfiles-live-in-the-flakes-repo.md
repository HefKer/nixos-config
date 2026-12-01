# Dotfiles live in the flake's repo, still outside the store

Status: accepted

The dotfiles were a repository of their own at `~/dots`. Adding a program meant
two commits in two repos, one installing the package and one adding its config,
and nothing could check that a link-set source existed. They are now the `dots/`
directory of this repository, merged in with their history, and the dotfiles
root is `~/nixos/dots`.

Nothing about how they are wired changes. The root is still an absolute string,
the links are still out-of-store symlinks, and an edit still applies with no
rebuild ([ADR-0001](0001-dotfiles-wired-by-home-manager-as-out-of-store-symlinks.md)).
The flake does not evaluate `dots/`; it only asks which of its paths exist.

## Considered options

- **Two repos.** What there was. Every cross-cutting change is two commits that
  can land apart, and the flake cannot see the other repo to check a link.
- **A git submodule.** One checkout, but still two commits per change, a pinned
  revision to bump, and a detached HEAD in the directory edited most.
- **Store copies of `dots/`.** The flake could now reach the files as a path,
  which makes this tempting. Rejected for the reasons in ADR-0001: a rebuild per
  edit, and read-only directories break write-back applications.

## Consequences

- `nix flake check` fails when a link-set source is missing from `dots/`. It
  sees only files git tracks, so a source left untracked fails it too.
- The checks get filtered sources, without `dots/` or with only its `.nix`
  files, and the wallpapers stay in Git LFS, so no check run copies them to the
  store. A new check that needs something from `dots/` takes a filtered source
  of its own, never the whole flake.
- Hooks, ignore rules and attributes for the dotfiles are scoped to `dots/`:
  the pre-commit checks run on paths under it, and `dots/.gitignore` and
  `dots/.gitattributes` stay nested so their patterns apply nowhere else.
- The dotfiles sync as part of the `nixos` Syncthing folder, whose ignore rules
  keep per-host and application-written files from syncing (ADR-0007).
- Application-written state now lands inside this public repository's working
  tree. `dots/.gitignore` is what keeps it out of commits.
- `~/dots` remained as a symlink to `~/nixos/dots` while paths that named it were
  rewritten, then deleted (HefKer/nixos-issues#225).
