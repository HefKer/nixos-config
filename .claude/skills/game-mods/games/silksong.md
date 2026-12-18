# Hollow Knight: Silksong

Why and sources: `/home/hefker/nixos/docs/research/mods-profile-silksong.md`.

## App id and roots

- App id `1030300`, library `/games/steam`, install `Hollow Knight Silksong`.
- Native Linux Unity (Mono) build; there is no Proton prefix. Steam runs it in pressure-vessel.
- One root: `BepInEx`. A plugin goes to `BepInEx/plugins/<namespace>-<name>/`, a preloader
  patcher to `BepInEx/patchers/<namespace>-<name>/`.
- Thunderstore packages are flat or carry `plugins/` / `patchers/` folders, with
  `manifest.json`, `icon.png` and `README.md` at the archive root. Give each package its
  destination under `BepInEx/` (see blockers).

## Loader and its launch

- BepInEx 5 (5.4.23.4 + Doorstop 4.4.1): Thunderstore
  `silksong_modding-BepInExPack_Silksong`, archive root `BepInExPack/`. The Nexus
  "BepInEx 5 with Configuration Manager" (mod 26) is Windows-only; skip it.
- Doorstop on Linux reads env vars only. For a modded selection the wrapper exports:
  - `DOORSTOP_ENABLED=1`
  - `DOORSTOP_TARGET_ASSEMBLY=<install>/BepInEx/core/BepInEx.Preloader.dll`
  - `LD_PRELOAD=<absolute path>/libdoorstop.so`, prepended to the existing value (mangohud
    also preloads).
  Vanilla exports none of these. Write an absolute path: pressure-vessel replaces
  `LD_LIBRARY_PATH`, which `run_bepinex.sh`'s bare `libdoorstop.so` relies on.
- `doorstop_config.ini`, `winhttp.dll` and `run_bepinex.sh` are unused under this launch.

## Where settings live

- Install dir, written at runtime: `BepInEx/config/BepInEx.cfg` and `<GUID>.cfg` per plugin,
  `BepInEx/cache/`, `BepInEx/LogOutput.log`, and on preloader failure
  `<install>/preloader_*.log`.
- Outside the install dir, shared by every selection and vanilla:
  `~/.config/unity3d/Team Cherry/Hollow Knight Silksong/` (saves, `prefs`, `Player.log`);
  SSMP keeps its settings in an `ssmp/` folder under the save dir.

## Sides

- Single-player: every mod is `client`, except SSMP (`SSMP-SSMP`, multiplayer from the game's
  menu), which is `shared`. Its standalone .NET server is a separate program, not a game mod.

## Overlay fit and blockers

The overlay carries everything under `BepInEx/`. Before the first entry builds:

1. `tree.nix` only strips a `root`; it needs a destination prefix per entry, or the
   Thunderstore install rules, to place packages under `BepInEx/plugins|patchers/<ns>-<name>/`.
2. The loader pack's game-root files (`libdoorstop.so`, `run_bepinex.sh`, `winhttp.dll`, …)
   fall outside the roots and fail the build. Take only `BepInEx/` from it, and give the
   wrapper `libdoorstop.so` from a store path; or allow listed game-root files.
3. The doorstop env through reaper + pressure-vessel is untested: confirm `LogOutput.log`
   appears on the first modded launch.
4. The selection layer must be user-owned (materialised): BepInEx creates `cache/`,
   `config/`, `patchers/`, and SSMP writes beside its DLL.
5. Clearing stale copy-ups after an update keeps `BepInEx/config/`.

## Quirks

- One loader, several names: `BepInEx-BepInExPack_Silksong` (deprecated),
  `silksong_modding-BepInExPack_Silksong`, and the generic `BepInEx-BepInExPack` /
  `bbepis-BepInExPack` some libraries require. Map all to one list key.
- Nexus domain `hollowknightsilksong`, game id `8136`.
- Thunderstore community `hollow-knight-silksong`; its "AI Generated" category tags such mods.
- Patch 1.1.33404 (build 27374781, 2026-12-14) is the Sea of Sorrow DLC update; check each
  mod's date against it.
