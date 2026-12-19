# Elden Ring

Why behind each fact: `/home/hefker/nixos/docs/research/mods-profile-elden-ring.md`.

## App and roots

- App id `1245620`, install `/games/steam/steamapps/common/ELDEN RING`, prefix
  `/games/steam/steamapps/compatdata/1245620`. Executable `Game/eldenring.exe`; Steam's Play
  runs `Game/start_protected_game.exe` (EAC).
- Mods never unpack into the install dir. Each mod is an me3 **package** (a folder laid out
  like the game's data: `regulation.bin`, `parts/`, `msg/`, `chr/`, `sd/` …) or a **native**
  (a DLL). An archive's package folder is its `root`.

## Loader and launch

- Loader: me3 (nixpkgs `me3`, installed in `modules/roles/workstation/gaming/packages.nix`).
  A selection is one `.me3` TOML profile: `profileVersion = "v1"`, top-level keys
  (`savefile`, `start_online`) **before** the first `[[supports]]` table, then
  `[[supports]] game = "eldenring"`, `[[packages]] path`, `[[natives]] path`. Paths are
  relative to the `.me3` file.
- Launch: `me3 launch -p <profile>.me3` with Steam running. me3 builds the Proton command
  itself from the app's Steam compat tool, runs `eldenring.exe`, injects its host, keeps the
  game offline from FromSoftware servers. No `%command%` mode: a launcher entry per
  selection runs it; vanilla is Steam's Play.
- Package dirs and DLLs may sit in `/nix/store` (me3 mounts it into the runtime), except a
  DLL that writes beside itself: give that selection a writable copy out of the store.

## Settings

- Saves and `GraphicsConfig.xml`: prefix `drive_c/users/steamuser/AppData/Roaming/EldenRing/`
  (`<steamid64>/ER0000.sl2` vanilla, `.co2` Seamless). A profile's `savefile` renames the
  save there.
- Seamless Co-op: `SeamlessCoop/ersc_settings.ini` beside `ersc.dll`, hand-edited (password,
  scaling). `cooppassword` stays out of the public repo.
- DLL mods: `config.ini`/`*Config.ini` and `log.txt` beside the DLL, logs rewritten each launch.
- me3: logs `~/.local/share/me3/logs/<profile>/`, cache `~/.cache/me3`, launch options in
  `~/.config/me3/me3.toml` `[game.eldenring]` (a `me3.toml` elsewhere applies only from cwd).

## Sides

- No server. Seamless Co-op (`ersc.dll`, a native) is `shared`: every party member runs the
  same mod version, game version, password and gameplay mods. Visual, camera and UI DLLs are
  `client`.
- Online with strangers = vanilla Steam launch only; modded saves never go back to `.sl2`.

## Overlay fit

- A loader-selected game (ADR 0017's exception): no overlay. Emit one `.me3` per selection,
  `savefile = "<selection>.<ext>"`, its paths into the selection's writable copy, plus a
  launcher entry running `me3 launch -p`. Play stays vanilla (EAC); a build mismatch
  launches vanilla too.
- Blockers before the first declared list, back to the user:
  - the install dir carries a hand install: Elden Mod Loader (`Game/dinput8.dll`,
    `mod_loader_config.ini`, `Game/mods/`), and `ELDEN RING/ELDEN VINS/` with its profiles;
    these move out first, then the user verifies files in Steam;
  - both ELDEN VINS profiles put `savefile` inside `[[supports]]`, so it is ignored;
  - me3 has not run since the move to `/games/steam`: one test launch first.

## Quirks

- Sources: Nexus domain `eldenring` (game id 4333); Seamless Co-op from GitHub
  `LukeYui/EldenRingSeamlessCoopRelease` (Nexus mod 510 mirrors it). Installed `ersc.dll` is
  v2.0.1; latest v2.0.3.
- Installed patch 1.17.2.0 (build 25827938). me3 0.13.0 open bugs on it: #877 crash at
  "hooking system allocator", #920 FXR freeze with `mem_patch = true` (set `mem_patch = false`
  in the profile if it freezes).
- me3 takes the first Steam library holding `compatdata/1245620`; a stray one under
  `~/.local/share/Steam` would hijack saves (me3 #844).
- GE-Proton creates empty `Game/DLC.bdt`/`DLC.bhd` when missing; Proton writes
  `Game/vkd3d-proton.cache`.
