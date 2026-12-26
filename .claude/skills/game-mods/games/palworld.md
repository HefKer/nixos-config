# Palworld

Why, sources and verified/unverified tags: `/home/hefker/nixos/docs/research/mods-profile-palworld.md`.
Checked against v1.1.1 "Bug fixes", build 27405241.

## App id and roots

- App id `1623730`; install `/games/steam/steamapps/common/Palworld`; prefix
  `/games/steam/steamapps/compatdata/1623730`.
- Roots: `Pal`. Add `Mods` only for a Workshop-layout package.
- Destinations under `Pal`:
  - UE4SS: `Pal/Binaries/Win64/dwmapi.dll` and `Pal/Binaries/Win64/ue4ss/`
  - Lua mods: `Pal/Binaries/Win64/ue4ss/Mods/<Mod>/`
  - Blueprint mods (`.pak` + `.json`): `Pal/Content/Paks/LogicMods/`
  - asset paks: `Pal/Content/Paks/~mods/`
- Most Nexus archives are flat, holding a bare `.pak` or `<Mod>/Scripts/`: give each entry a
  `to` under `Pal`, e.g. `to = "Pal/Binaries/Win64/ue4ss/Mods/<Mod>"`.
- A Lua mod loads when its folder holds `enabled.txt`; one without needs its line in
  `ue4ss/Mods/mods.txt`, which UE4SS's entry ships.

## Loader and its launch

- Use UE4SS from `Okaetsu/RE-UE4SS` (the Palworld build, which adds
  `MemberVariableLayout.ini`). Avoid upstream UE4SS-RE: without that file, mods that read
  enums crash. Current release: `palworld-4.0.0`, asset `UE4SS-Palworld.zip`. Its zip holds
  `dwmapi.dll` and `ue4ss/`, which go under `Pal/Binaries/Win64`.
- It predates v1.1 but loads clean here on v1.1.1 (solo, build 27405241, 2026-12-21). After each
  patch, check the fork's releases and the Workshop item 3625223587 date.
- PalSchema 0.6.73 or later: 0.6.72 misses four v1.1 signatures (Okaetsu/PalSchema#158). A world
  holding items from a removed PalSchema mod can crash on load, so such mods are permanent.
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
- Per-mod configs sit beside the mod's `Scripts/`, except those that save to the prefix (below).
- The log is `Pal/Binaries/Win64/ue4ss/UE4SS.log`, in the selection's
  `/games/mods/overlay/palworld/<selection>/upper`.

Prefix:

- `drive_c/users/steamuser/AppData/Local/Pal/Saved/SaveGames`: saves, owned per selection.
- `drive_c/users/steamuser/AppData/Local/Pal/Saved/Config/`: game config, shared; the list's `config`.
- `…/Pal/Saved/Mods/` (HUD Locator, Accessory Toggler), `…/Pal/Saved/PalInsight*Settings.lua` and
  `…/Pal/Saved/PalCraftingBills-*`: mod settings that every selection shares.
- `…/Pal/Saved/OwnMod-<Mod>-<world>.txt`: what our own mods remember.
- `…/Pal/Saved/Crashes/`: crash dumps.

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

## Writing our own mod

When no mod does the job, or one does it without a licence to change it, write a UE4SS Lua mod
from the template: [`pkgs/pal-mods/README.md`](../../../../pkgs/pal-mods/README.md) has the
steps, the shared code and how to read the game's own names, and the
[`own-mods`](../../../../pkgs/own-mods/skill/SKILL.md) skill has the rules every own mod follows. Its entry has `own` in place of
a fetched file's name and hash.

## Overlay fit and blockers

ADR 0017's overlay carries Palworld: mods and every file they write sit in the install dir.
The mod list is `palworld.nix`; its selections are `solo` (default) and `online`. After
each patch check UE4SS first: every selection deploys it and solo's permanent mods need it, so while
it is broken pause solo and hold it, which leaves online its asset paks.

## Quirks

- UE4SS fires a key bind only on an exact modifier match, so Shift+F5 leaves a mod's plain F5 alone.
  Pal Toolkit reads raw keys and ignores modifiers. No Building Restrictions hardcodes F5–F11.
- UE4SS polls the held keys every 5 ms, so a mod that sends a key holds it 20 ms: against a stand-in
  for that poll under Proton 11, an instant press reached the window but not the poll.
- The mod menu popup sends combos through `dots/scripts/game-send`. A key held as the popup closes
  reaches that poll too, with no key-down to the window, so its entries avoid the letters mods bind plain.
- A Workshop package has no `enabled.txt`, since the game's own loader enables it: give it one as
  an entry of its own, as `remote-fast-travel-enabled` does. Subscribe to the item alone, never the
  Workshop UE4SS it asks for.
- A crash at `Palworld-Win64-Shipping.exe+0x12fe8ba` (build 27405241) is a UI image drawn after its
  texture was unloaded, seen since 2026-12-20: suspect mods that draw icons, not the newest mod.
  History and next steps are in the living notes.
- Sources:
  - Nexus domain `palworld`, game id `6063`: the main source.
  - GitHub: UE4SS and PalSchema.
  - Steam Workshop: packages with `Info.json`. Map the `InstallRule` types to the
    destinations above.
  - Thunderstore `palworld`: about 20 packages; ignore.
- A mod that ships pak and UE4SS versions: pick one.
