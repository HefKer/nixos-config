# Skyrim Special Edition

Why and sources: `/home/hefker/nixos/docs/research/mods-profile-skyrim-se.md`.
Researched against runtime 1.7.104, build 24914197.

## App id and roots

- App id `489830`; install `/games/steam/steamapps/common/Skyrim Special Edition`; prefix
  `/games/steam/steamapps/compatdata/489830/pfx`.
- Read the runtime from the exe, not the patch notes:
  `exiftool SkyrimSE.exe | grep 'File Version'`. Every SKSE DLL plugin must support that runtime.
- Roots: `Data` (plugins, BSAs, loose assets, `Scripts`, `SKSE/Plugins`, `MCM`) plus root-level
  files (SKSE's loader and DLL; ENB's `d3d11.dll`, `enbseries`).
- Most archives are `Data`-relative (`meshes/`, `textures/`, `*.esp` at the top): such a mod
  lands under `Data/`, not at the install root. A `fomod/` folder means an installer whose options
  pick files: choose them with the user before adding the entry.

## Loader and its launch

- SKSE64: Steam AE build on Nexus only (`skyrimspecialedition/30379`, file "SKSE64 Steam"); pick
  the build whose game version equals the runtime (2.3.1 ↔ 1.7.104). Ship its root `.exe`/`.dll`
  and `Data/Scripts/*.pex`.
- Address Library (`skyrimspecialedition/32444`) "All in One (<runtime>)": every DLL plugin
  `requires` it. SKSE 2.3.x notes plugins built before 1.7.x need rebuilds: check each plugin's
  files for a 1.7.104 build.
- Steam's Play runs `SkyrimSELauncher.exe` under Proton. Start SKSE by shipping
  `skse64_loader.exe` renamed `SkyrimSELauncher.exe` in the selection's layer (the loader allows any
  name but `SkyrimSE.exe`), or by swapping that last `%command%` arg in the wrapper.
- A Steam update to a new runtime breaks SKSE until a matching build ships: run the update branch.

## Where settings live

- Install dir (selection's upper): `Data/MCM/Settings/<mod>.ini` (MCM Helper), plugin configs under
  `Data/SKSE/Plugins/`.
- Prefix `drive_c/users/steamuser/AppData/Local/Skyrim Special Edition/Plugins.txt`: load order and
  activation, rewritten by the game at runtime.
- Prefix `drive_c/users/steamuser/Documents/My Games/Skyrim Special Edition/`: `Skyrim.ini`,
  `SkyrimPrefs.ini`, `Saves/` (`.ess` and SKSE co-saves), `SKSE/` logs.

## Load order

- `Plugins.txt`: one plugin per line in load order, `*` prefix = active, Windows-1252.
  `Skyrim.esm`, `Update.esm`, `Dawnguard.esm`, `HearthFires.esm`, `Dragonborn.esm` and the
  `Skyrim.ccc` entries present in `Data/` load first and stay out of the file.
- A plugin in `Data/` that `Plugins.txt` doesn't list with `*` stays inactive: every mod with a
  plugin needs its line in the selection's order.

## Sides

Single-player: every mod is `client`.

## Overlay fit and blockers

The overlay carries `Data/` and the root files; vanilla (no overlay) runs without SKSE. Before
adding the first Skyrim mod list, these go back to the user, since each needs work in
`modules/roles/workstation/gaming/mods/`:

1. `Plugins.txt`, saves and inis sit in the prefix, shared by every selection and vanilla. A
   selection needs its own `Plugins.txt` (and saves) mounted or written by the wrapper.
2. `tree.nix` rejects root-level files (SKSE's loader and DLL).
3. No option to place a `Data`-relative archive under `Data/`; `root` only strips a folder.
4. Loose-file overwrites between mods are normal here and need a declared priority; `tree.nix`
   fails on them.
5. `tree.nix` fails on case-variant dirs (`Textures`/`textures`), common in Skyrim archives.
6. No FOMOD choices.

## Quirks

- A Wabbajack list (on Linux through Jackify) is its own MO2 instance, Stock Game copy, Steam
  shortcut and prefix, pinned to the list's runtime: keep it beside the declared list, never inside
  a selection.
