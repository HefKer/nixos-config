# Sun Haven

Checked against patch 3.1.3b, build 24721658. The loader and log lines are confirmed by a launch on 2026-12-27.

## App id and roots

- App id `1432860`; install `/games/steam/steamapps/common/Sun Haven`; prefix
  `/games/steam/steamapps/compatdata/1432860`. Windows build under Proton, Unity 2022.3 Mono.
- Roots: `winhttp.dll`, `doorstop_config.ini`, `BepInEx`. Most archives are a bare DLL or one
  folder: `to = "BepInEx/plugins"`.
- Nexus domain `sunhaven`; Thunderstore community `sun-haven`.

## Loader and its launch

- BepInEx 5 from nexus:sunhaven/30 (Windows-Wine-Proton file), with ConfigurationManager on F1.
  `dllOverrides.winhttp = "n,b"`.
- p1xel8ted's mods hard-require Keep Alive (nexus:sunhaven/31). The pack bundles an older one, so
  `keep-alive` overrides `bepinex`.
- Two p1xel8ted downloads arrive without an extension: fetch them with `--name <mod>-<version>.zip`,
  or the tree places the zip as a plain file.

## Settings, saves, log

- Settings: `BepInEx/config/<GUID>.cfg`. A partial file is enough, BepInEx fills in the rest, so
  presets are single-file entries with `to = "BepInEx/config"`.
- Saves: `AppData/LocalLow/Pixel Sprout Studios/Sun Haven/Saves/*.save` in the prefix, with the
  game's own `Backups/`. Steam Cloud syncs them.
- Log: `BepInEx/LogOutput.log`, Unity's lines included.

## Checking a mod against the build

Game code is `Sun Haven_Data/Managed/SunHaven.Core.dll` (namespace `Wish`), menus' loader in
`SunHaven.Loading.dll`. Decompile with `ilspycmd` and check each `HarmonyPatch` target exists.

## Sides

A mod that adds shared state (HiccupsQOLFixes) is `shared`: every player needs it. The rest are `client`.

## Our own mods

`pkgs/sun-haven-mods` (C#). After a game update run its `check-names` against the new build, and
`mods/QuestGuide/make-places` for Quest Guide's place list.
