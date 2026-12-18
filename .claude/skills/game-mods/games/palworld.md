# Palworld

Why, sources and verified/unverified tags: `/home/hefker/nixos/docs/research/mods-profile-palworld.md`.
Checked against v1.1 "SIDE BY SIDE", build 27199634.

## App id and roots

- App id `1623730`; install `/games/steam/steamapps/common/Palworld`; prefix
  `/games/steam/steamapps/compatdata/1623730`.
- Roots: `Pal`. Add `Mods` only for a Workshop-layout package.
- Destinations under `Pal`:
  - UE4SS: `Pal/Binaries/Win64/dwmapi.dll` and `Pal/Binaries/Win64/ue4ss/`
  - Lua mods: `Pal/Binaries/Win64/ue4ss/Mods/<Mod>/`
  - Blueprint mods (`.pak` + `.json`): `Pal/Content/Paks/LogicMods/`
  - asset paks: `Pal/Content/Paks/~mods/`
- Most Nexus archives are flat, holding a bare `.pak` or `<Mod>/Scripts/`. Give each entry a
  destination under `Pal`. If the schema has no field for one yet, take it to the user
  before you add the entry.

## Loader and its launch

- Use UE4SS from `Okaetsu/RE-UE4SS` (the Palworld build, which adds
  `MemberVariableLayout.ini`). Avoid upstream UE4SS-RE: without that file, mods that read
  enums crash. Current release: `palworld-4.0.0`, asset `UE4SS-Palworld.zip`. Its zip holds
  `dwmapi.dll` and `ue4ss/`, which go under `Pal/Binaries/Win64`.
- The build predates v1.1 and no one has confirmed it runs on it. After each patch, check
  the fork's releases and the Workshop item 3625223587 date.
- Launch under Proton with steam-config-nix `dllOverrides.dwmapi = "n,b"`, as Cyberpunk does
  for winmm and version.
- Keep the game's own mod loader off (`bGlobalEnableMod=False` in `Mods/PalModSettings.ini`).
  Loose files in the install dir load whether it is on or off. A Workshop UE4SS alongside
  `dwmapi.dll` loads UE4SS twice and crashes.
- `-NoMods` forcibly disables the official loader's mods; `--disable-ue4ss` keeps the proxy but skips UE4SS.

## Where settings live

Install dir, so each selection's writable upper:

- `Pal/Binaries/Win64/ue4ss/UE4SS-settings.ini`: ship `bUseUObjectArrayCache = false` and
  `GuiConsoleEnabled = 0`.
- `ue4ss/Mods/mods.txt`: `BPModLoaderMod : 1` is required for Blueprint mods. Add a line for
  each Lua mod.
- `Mods/PalModSettings.ini`: written by the game's Mod Management menu.
- `Mods/ManagedMods/`: written by the game's Mod Management menu, along with `.bak` files.
- Per-mod configs sit beside the mod's `Scripts/`.

Prefix, shared by every selection:

- `drive_c/users/steamuser/AppData/Local/Pal/Saved/SaveGames`: saves.
- `drive_c/users/steamuser/AppData/Local/Pal/Saved/Config/Windows`: game config.

## Sides

- `client`: UI, map and visual mods. Read the mod's description: it states whether the mod
  is for clients only, servers, or both.
- `server`: world-logic mods. They run wherever the world runs: in your own game when you
  are solo or hosting, or on a dedicated server.
- `shared`: content mods that add items, Pals or buildings (LogicMods, PalSchema). Both ends
  need them, and a world saved with them won't load without them.
- Selections:
  - solo or hosting: `[client shared server]`
  - joining a friend: `[client]`
  - a friend's modded server: `[client shared]` with exactly the server's content mods
- A dedicated server is its own app (`PalServer`). Its mods load only on the Windows build,
  and only packages whose `InstallRule` has `"IsServer": true`. Modded clients join unless
  the server sets `bAllowClientMod=False`. Official servers refuse mods.

## Overlay fit and blockers

ADR 0017's overlay carries Palworld: mods and every file they write sit in the install dir.
Blockers:

- Deploy the selection tree as a user-owned copy. UE4SS and BPModLoaderMod create
  directories at runtime (`LogicMods`, `ue4ss/Mods/*`).
- Clear the upper on a buildid change: a stale `PalModSettings.ini` or `.bak` file shadows
  the new patch's files.
- Saves are shared across selections. Open a world only under the selection that made it.
- Hold UE4SS-dependent mods after each patch until UE4SS is confirmed on it.

## Quirks

- Sources:
  - Nexus domain `palworld`, game id `6063`: the main source.
  - GitHub: UE4SS and PalSchema.
  - Steam Workshop: packages with `Info.json`. Map the `InstallRule` types to the
    destinations above.
  - Thunderstore `palworld`: about 20 packages; ignore.
- A mod that ships pak and UE4SS versions: pick one.
