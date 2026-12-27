# Mod lists are tagged Nix, selected by filter

Status: accepted; the single selection, switched by rebuild, is replaced by ADR 0017
once that is accepted.

Each game's mods are declared in a Nix file of their own (HefKer/nixos-issues#466). An
entry is the `{ name; hash; url; page; }` that `mod fetch` prints, plus `side`
(`client` / `shared` / `server`), `type` (`visual` / `performance` / `qol` / `fix` /
`content` / `library`), the names it `requires`, and an optional `hold`. A mod can
also belong to named **playthroughs**: `playthrough` is a list, so a playthrough that
builds on another (Calamity-Hard on Calamity) tags the shared mods with both, with no
"extends" (HefKer/nixos-issues#489). A game's single **mod selection** names the
types it enables and at most one playthrough, and nothing else. The deployed set is
the mods matching that selection plus everything they `requires`, minus held mods and
whatever needs them. Changing the selection means editing a line and rebuilding.

Requirements are data, so eval fails when a mod `requires` a name the list doesn't
hold. A `library` is never enabled by type, only pulled in through `requires`. A
`hold = { hash; why; }` keeps out the build whose hash it names, along with every mod
that requires it. Once an update gives the entry a different hash, the hold no longer
matches: eval warns that it is stale and the mod comes back. This is the
`tml-packs` `held.txt` behaviour, with dependents worked out from `requires` instead
of being listed by hand.

`permanent = "<what a world loses>"` marks a mod whose removal damages a world
(HefKer/nixos-issues#508). A hold that would drop one from a selection, directly or
through `requires`, fails eval with the mod and the hold named, unless that selection
is paused: its tree then ignores holds, and the hold still applies to the others. A permanent mod leaves
only by deleting its entry, after the author's removal steps; until then its selection
is paused (ADR 0017).

`test = { hash; build; played; }` records that a mod launched with a clean log on that
file and game build, `played` meaning the user also saw it work in game. It counts only
while both match the entry's `hash` and the list's `build`, so an update or a bumped
`build` clears it without an edit. `mod labels <list> [selection]` lists what each
selection deploys with both.

Where an entry's files land (HefKer/nixos-issues#484): `root` names the archive folder
to take, and `to` (default the install root) is where its contents land, so an entry
can take part of an archive. A download whose name isn't `.zip`, `.7z`, `.rar` or
`.tar.*` is a single file placed as-is under `to`. An entry for a mod of our own has
`own = "<folder>"`, naming its source in `pkgs/pal-mods/mods/` or `pkgs/sun-haven-mods/mods/`, in place of the fetched file's
name and hash. A game's `roots` name the
top-level folders *and files* a mod may write. Two mods shipping different copies of
one file fail the build unless one lists the other in `overrides`, and then its copy wins.
Folder names differing only in case fold to one spelling: the install dir's, else the
first mod's. FOMOD installers aren't run: each option picked when adding the mod is
its own entry on the same file, with its own `root` and `to`. Loaders that need a
renamed exe (SKSE) are started by the game's launch wrapper, not by renaming files.

## Considered options

- **A TOML or JSON data file per game.** Rejected: `mod fetch` already prints Nix,
  agents edit Nix as easily, and the eval checks would sit in a second file.
- **Named packs listing their mods** (the `tml-packs` shape, with stackable and
  standalone packs). Rejected: every new mod has to be added to a pack by hand as
  well as tagged. Tags plus a filter give the same groups from one field.
- **Building every set and switching at runtime** (`mod use <game> <set>`).
  Rejected: the active set would live outside the config, and steam-config-nix's
  `place` puts the declared directory back on every activation.
- **A stale test mark warns, like a stale hold.** Rejected: every bumped `build` would
  warn once per mod.
- **A hold as a plain flag, lifted by hand.** Rejected: nothing would say when a
  fixed build had landed.

## Consequences

- Trying a different playthrough or dropping a type costs a rebuild.
- A server build selects by `side` from the same list; no second list is kept.
- tModLoader moves onto this schema as a loader-selected game (ADR 0017,
  HefKer/nixos-issues#489): each selection owns a copy of tModLoader's data dir with its
  `enabled.json`, entries pin the verified build's single `.tmod`, `requires` comes from
  each `.tmod`'s `build.txt`, and `tml-packs` retires with that move.
