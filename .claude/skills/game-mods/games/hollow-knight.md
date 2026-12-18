# Hollow Knight

Why behind each line: `/home/hefker/nixos/docs/research/mods-profile-hollow-knight.md`.

## App id and roots

- App `367520`, library `/games/steam`. Installed copy is the Windows depot under Proton
  (prefix `compatdata/367520`); the game also ships native Linux (`hollow_knight.x86_64`).
- Patch 1.5.12620 = build 22529139, Unity 6 (`hollow_knight_Data/StreamingAssets/BuildMetadata.json`
  `revision` names the patch).
- Root: `hollow_knight_Data`, and only under ADR 0017's overlay: it is also the game's data dir.
  Everything lands in `hollow_knight_Data/Managed`.

## Loader and its launch

- Loader: Modding API, `hk-modding/api`. Its release zip is flat and replaces files in
  `hollow_knight_Data/Managed` (`Assembly-CSharp.dll`, MMHOOK, MonoMod). No DLL override, no
  launch arg: the game loads it as its own assembly.
- Pick the API release by game build from its tag (`<game version>-<api version>`): 1.5.12620 →
  `1.5.12620-78` (pre-release); 1.5.78.11833 → `1.5.78.11833-77`. Pick the zip by platform:
  `windows` under Proton, `linux` native. The release notes list each zip's sha256.
- Mods: each in its own `hollow_knight_Data/Managed/Mods/<Name>/` (`<Name>` = the modlinks
  `Name`). The loader reads DLLs one folder deep and skips `Mods/Disabled`. A `.zip` extracts into
  that folder (strip a leading `hollow_knight_Data/Managed/Mods/` if the zip has one); a `.dll`
  goes in as-is.
- Index: `hk-modding/modlinks` `ModLinks.xml`: per mod a GitHub URL, `SHA256` (hex of the file),
  `Dependencies` by `Name` (map to `requires`). It has no game-version field: check each mod's
  repo releases for the build it targets. Lumafly maps 1.5.12620 → modlinks `main`, 1.5.78.11833 →
  commit `6f68dbc`, 1.4.3.2 → `FrostyTwilight/modlinks-1432`.
- On 1.5.12620 these fail to load (api issue #186): mods hooking `On.Language.Language`, mods
  built on MonoMod.Utils 21 (`FastReflectionDelegate`), mods using `TMPro`. A mod with no release
  after 2026-12-07 counts as 1.5.78-only until its repo says otherwise.

## Where settings live

Save dir: Proton `/games/steam/steamapps/compatdata/367520/pfx/drive_c/users/steamuser/AppData/LocalLow/Team Cherry/Hollow Knight/`,
native `~/.config/unity3d/Team Cherry/Hollow Knight/`. The API writes there:
`ModdingApi.GlobalSettings.json` (in-game per-mod on/off), `<ModClass>.GlobalSettings.json`,
`user<N>.modded.json`, `ModLog.txt`. Steam Cloud syncs only `*.dat`.

A mod reads and writes `<ModClass>.GlobalSettings.json` next to its DLL instead when that file
exists: ship it in the mod's folder to give a selection its own settings.

## Sides

Single-player; mods are `client`. HKMP: `HKMP.zip` is `client` (hosts in-game too),
`HKMPServer.zip` is `server` (Mono, `serversettings.json`). Read each HKMP add-on's README for
its side.

## Overlay fit and blockers

The overlay carries it: file replacement in `Managed` plus `Managed/Mods/` (which the loader
creates at launch, into the writable dir). Before writing a list:

- `tree.nix` places by archive top folder and `bsdtar`-extracts; this game needs a per-mod
  destination folder and bare-`.dll` downloads. Return to the user until the schema has both.
- ADR 0016 `place` must never deploy this game: it would replace `hollow_knight_Data` whole.
- Save-dir settings and `user<N>.modded.json` are shared by every selection.

## Quirks

- 1.5.78.11833 and 1.4.3.2 are Steam beta branches with fuller mod support; switching branch
  swaps the one install for every selection, so ask the user before targeting one.
- A game patch makes the API's `Assembly-CSharp.dll` stale: re-pin the API release by tag after
  every update.
- The game keeps a backup save `user<N>_<old version>.dat` when it upgrades a save.
