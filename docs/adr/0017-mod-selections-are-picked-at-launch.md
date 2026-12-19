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

## Considered options

- **steam-config-nix `place` into the install dir** (ADR 0016, built in #467).
  Dropped: it rewrites every changed file at each activation and boot, so swapped
  sets end up mixed, and a vanilla launch would still carry the mods.
- **`place` for single-selection games, overlay for the rest.** Rejected: two deploy
  paths, two sets of bugs.
- **A second install per selection.** Rejected: Steam holds one install per app, and
  a copy doubles disk use.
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
- Research: `docs/research/mods-launch-switching.md` (main checkout only).
