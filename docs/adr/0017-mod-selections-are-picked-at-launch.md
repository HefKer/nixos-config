# Mod selections are picked at launch, through an overlay

Status: accepted; the Cyberpunk prototype (HefKer/nixos-issues#477) launched through
Steam, Proton and pressure-vessel under the overlay, kept the install dir untouched and
loaded the mods exactly as files placed in the install dir do

A game can need different mods per session: Palworld solo wants server-side mods,
joining someone else's game wants client-only ones. So a game holds several named
**mod selections** (HefKer/nixos-issues#475), each listing the `sides` it deploys
(solo `[client shared server]`, online `[client]`) next to ADR 0016's types and
playthrough. A friend's modded server is just one more selection. Every selection is
built at eval; none is switched by rebuild.

Mods stop going into the install dir. The game's wrapper starts it under `bwrap
--overlay`, layering the chosen selection's tree and a writable dir of that
selection's own over the untouched install, so a cache built for one selection never
reaches another. Steam's Play launches the game's `default` selection. A launcher
entry per selection, plus one for vanilla, writes a one-shot pick and starts the game
through Steam; a pick no launch takes within 5 minutes lapses. Vanilla is the
install with no overlay, which the update guard (#468) uses.

`paused = { <selection> = "<why>"; }` in a mod list launches that selection vanilla with
the reason as a notification, whatever build is installed, while the list's other
selections keep their mods (HefKer/nixos-issues#508). It is for a permanent mod
(ADR 0016) that breaks: solo waits, online moves on to the new `build`. Like an update
guard mismatch, `mods-pick --ignore-build` runs a paused selection anyway.

A **load test** (HefKer/nixos-issues#507) goes through the same launch: `mods-test` writes a
pick marked as a test, and the wrapper then runs the selection over throwaway copies of its
dirs and of the whole Proton prefix, inside a headless `cage`, with the user's displays,
sound and controllers masked. The real saves, prefix and selection dirs are out of its reach, and Steam Cloud
sees only the real prefix, so it has nothing to upload. A test never falls back to vanilla: it stops
instead. A list opts in with `loadTest`, which says how its loader's log shows the main menu.

A **loader-selected game** is the one exception (HefKer/nixos-issues#486): its own
loader already picks mods per launch from outside the install and leaves the install
untouched, as me3 does for Elden Ring. Its mod list renders one loader profile per
selection instead of an overlay layer: we only write the loader's file, the loader
does the deploy, so this is not a second deploy path of ours. The loader launches
outside Steam's launch command, so Steam's Play stays vanilla, there is no `default`
and no one-shot pick, and each selection's launcher entry runs the loader directly.
Everything else holds as for overlay games: each selection's tree is copied into its
writable dir and the loader profile points there, with the same settings keep-list,
build-stamp clearing and backup; an update guard mismatch launches vanilla through
Steam with a notification, and `mods-pick --ignore-build` runs the loader anyway.
Separate saves come from the loader where it renames them per profile (me3's
`savefile`, seeded from the vanilla save), since no wrapper of ours can bind-mount
under it.

## Considered options

- **steam-config-nix `place` into the install dir** (ADR 0016, built in #467).
  Dropped: it rewrites every changed file at each activation and boot, so swapped
  sets end up mixed, and a vanilla launch would still carry the mods.
- **`place` for single-selection games, overlay for the rest.** Rejected: two deploy
  paths, two sets of bugs.
- **A second install per selection.** Rejected: Steam holds one install per app, and
  a copy doubles disk use.
- **Elden Ring through the overlay too.** Rejected: it would overlay
  `start_protected_game.exe` with a proxy loader to reach what me3 already does.
- **A verified `build` per selection**, to pause one by leaving its build behind.
  Rejected: a mod shared by two selections carries one test mark, which would then have
  two builds to match, and an old build number doesn't say why the selection waits.
- **A variable typed into Steam's launch options.** Rejected: steam-config-nix owns
  that field and overwrites it.

## Consequences

- Each selection's tree is copied once out of the store, since overlayfs can't use
  store dirs as they are.
- After a game update, files the game rewrote into a selection's writable dir can go
  stale and need clearing.
- Files outside the install dir (prefix or home) that a game's profile declares as
  the selection's own, such as saves and load order, get a dir per selection that
  the wrapper bind-mounts over them, seeded once from vanilla's copy. Shared game
  settings and vanilla keep the real paths (HefKer/nixos-issues#485).
- The Proton prefix stays in Steam's `compatdata/<id>`. Moved elsewhere, Steam
  still builds a prefix there and syncs Cloud saves into it, apart from the one
  the game runs on. An uninstall can delete the game's own config and vanilla's
  local saves: Cloud and the mod backup hold the saves, and the backup alone holds
  the config each mod list declares (HefKer/nixos-issues#495).
- A selection's own saves never reach Steam Cloud: the mod backup is their only
  off-machine copy.
- Research: `docs/research/mods-launch-switching.md` (main checkout only).
