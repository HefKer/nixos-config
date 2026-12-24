# Sons of the Forest

Researched against the 2025-10-03 "Unity security update", build 20228174. RedLoader with
eight client mods ran here on that build in single player (2026-12-24); joining a friend is untested.

## App id and roots

- App id `1326470`; install `/games/steam/steamapps/common/Sons Of The Forest`; prefix
  `/games/steam/steamapps/compatdata/1326470`. Unity 2022.2.16, IL2CPP.
- Roots: `version.dll`, `doorstop_config.ini`, `_Redloader`, `Libs` (library mods), `Mods`, `UserData`.
- An archive usually holds `Mods/<Mod>.dll` and `Mods/<Mod>/manifest.json`. One without the `Mods`
  folder (Drag Blueprints) needs `to = "Mods"`.

## Loader and its launch

- RedLoader 0.8.6 (`ToniMacaroni/RedLoader`), under Proton with `dllOverrides.version = "n,b"`.
  Never add BepInEx beside it.
- A selection's first launch downloads Unity libraries from `unity.bepinex.dev` and generates
  `_Redloader/Game`: about 10 s here, and it needs the network. So does the first after a game update.
- It works here on Proton Experimental 11.0. Reports elsewhere are mixed (RedLoader issue #39). To tell a loader problem from a mod's,
  build a selection with one small mod.

## Where settings live

- Install dir, so the selection's upper: `UserData/*.cfg` (TOML, `[Category]` then `key = value`),
  the loader's own in `UserData/_Redloader.cfg`. In game: the Mods tab of the main or pause menu.
- Log: `_Redloader/Latest.log` in the selection's upper.
- Prefix `drive_c/users/steamuser/AppData/LocalLow/Endnight/SonsOfTheForest/`: `Saves/<steamid>/`
  (`MultiplayerClient` is a guest's character), `SonsGameSettings.cfg`, `Player.log`.
- Each selection owns its `Saves` folder, since Bring the Printer writes its structures into worlds.
  The game keeps solo, hosted and guest saves in separate folders in it (`SinglePlayer`, `Multiplayer`,
  `MultiplayerClient`), a guest's by world: one world joined from two selections has two characters.
- A mod made with `CreateCategory` instead of `CreateFileCategory` keeps its options in `_Redloader.cfg`.

## Sides

- `client`: UI, controls, the player's own animations. RedLoader's source has no check of the other
  players' mods.
- `server`: runs where the world does, the host in peer-to-peer. A client copy only changes what
  that player sees: PrefabRepair raises a local health number.
- `shared`: anything the site marks `requiresAllPlayers`.
- "Works in multiplayer" on a page often means hosting. Look in the decompiled DLL
  (`ilspycmd` from nixpkgs) for `BoltNetwork` and Bolt events: a mod that changes the world with
  neither isn't safe for a guest.

## Sources

- `sotf-mods.com` is the main one. `https://api.sotf-mods.com/api/mods?page=N&limit=100` lists every
  mod with `modSide`, `requiresAllPlayers` and `lastReleasedAt`.
  Fetch with `mod fetch https://sotf-mods.com/mods/<author>/<mod>/download/<version> --name <mod>-<version>.zip`,
  then cut `page` back to the mod's page. `mod info` and `mod outdated` don't read this site:
  compare versions through the API.
  Bug reports: `https://api.sotf-mods.com/api/comments?mod_id=<id>`, `<id>` being the numeric one
  from the mods list. `modSide` and `isMultiplayerCompatible` are often unset: read the DLL.
- Nexus domain `sonsoftheforest`: tempbito's mods, and much that is on sotf-mods.com too, with save
  files and cheat menus mixed in. No Steam Workshop.
- Thunderstore's mods need BepInEx, so none of them fits this list.

## Quirks

- A clean `Latest.log` still holds four interop lines: `Baselib_ErrorState` unsupported, `Failed to
  restore 2 fields`, `674 methods`, and `1094 failed` in the unstrip statistics. Expect one `Loaded
  mod` line per mod, some with a blank name.
- Prefab Repair logs one `HarmonyException` on `ApplyGoldPlating` at startup; it stops that mod's gold-plating
  hook only.
- Anim and Cutscene Control applies its eating and bag-opening skips only once its settings panel
  has been closed in that session; crafting and first-look skips apply on spawn.
