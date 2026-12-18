# ZERO Sievert

Why and sources: `/home/hefker/nixos/docs/research/mods-profile-zero-sievert.md`. Facts
marked *unverified* there stay unverified here; re-check them before relying on them.

## App id and roots

- App id `1782120`, Windows-only under Proton; install `/games/steam/steamapps/common/ZERO Sievert`,
  prefix `/games/steam/steamapps/compatdata/1782120/pfx`. Wine sees the library as `S:`.
- Roots: `Mods` (official Mod API mods, one folder per mod) and `VM` (GMLoader and its
  mods). Give an archive that unpacks to a bare mod folder a `root` landing it under `Mods/`.
- Leave `ZS_vanilla` alone: updates overwrite it.

## Loaders and launch

Read each mod's description to tell which loader it needs:

- **Official Mod API**: a folder with `meta.ini`, `init.script`, `icon.png`, Catspeak scripts.
  The game loads it itself from `Mods/<name>/` or a Workshop subscription. Default launch
  (YYC, `ZERO Sievert.exe`). Fetch Workshop items with `mod fetch workshop:<id>`.
- **GMLoader** (Nexus `zerosievert` mod 34, game id `5609`; a Linux build is file 1911):
  recompiles `VM/data.win` from `VM/backup.win` and must run after every change to its mod
  set, before the game. Its mods only work under launch option 1, `VM\ZERO Sievert.exe`
  ("legacy VM"). It breaks on every game update until it ships the new data hash. C#-script
  mods run unsandboxed code: flag them to the user.

## Where settings live

All under `pfx/drive_c/users/steamuser/AppData/Local/ZERO_Sievert/`, outside the install:

- `mods_enabled.json`: enabled state keyed by each mod's `meta.ini` `name`.
- `installed_mods.json`: Workshop subscriptions the game registered.
- `FileDataWrite` per-mod data: location unknown.
- Crash reports, settings, saves (`<steamid>/`).

## Sides

Solo plus peer-hosted co-op up to 4. Take `side` from `meta.ini` `coop=`:

| `coop=` | side |
|---|---|
| `client` | `client` |
| `host` | `server` |
| `required` or absent | `shared` |
| `none` | `shared`; tell the user it breaks co-op |

GMLoader mods: `shared`. A guest needs the host's shared mods at the same version, so a
guest selection is `[client shared]`, not `[client]`.

## Overlay fit and blockers (ADR 0017)

Official API mods fit: the selection tree carries `Mods/<name>/`. Before a list deploys,
resolve with the user:

1. `mods_enabled.json` sits in the prefix, shared by every selection: the wrapper has to
   write it per selection.
2. Workshop subscriptions load in every selection, vanilla included, from outside the
   overlay; the in-game browser and co-op's "Get the host's mods" add more. Declared mods
   must not also be subscribed.
3. GMLoader selections need a pre-launch GMLoader run inside the overlay (its output lands in
   the selection's writable dir) and launch option 1.

## Quirks

- `~/dev/scripts/sv-install.sh` is for Stardew Valley; ignore it here.
- The game starts mod-free after a crash during mod loading (`mods_loading.flag`); check the
  game's notice before calling a mod broken.
- A missing `requires=` dependency only logs; the mod still loads.
