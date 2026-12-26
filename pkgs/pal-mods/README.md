# Our own Palworld mods

UE4SS Lua mods, one folder each under `mods/`. The build adds `shared/` and `enabled.txt`
to each, so no mod depends on another at runtime, and fails if a mod's tests do. MIT licensed.

What a mod may bind, offer as an option, log and test is in the
[`own-mods`](../own-mods/skill/SKILL.md) skill.

## Start one

1. `pkgs/pal-mods/new-mod MyMod` copies `template/` and prints the mod-list entry.
2. Write it. `Scripts/main.lua` holds the game calls; rules worth testing on their own go in a
   module beside it, as in `mods/RecipeHider/Scripts/rules.lua`. `config.lua` holds the options.
3. Cover it in `test.lua`, which runs the real `main.lua` against `tests/fake.lua`: include the
   game answering nothing, a restart, and the menu closing.
4. `git add pkgs/pal-mods && nix build .#pal-mods --no-link -L` syntax-checks and tests every mod.
5. Paste the entry in `palworld.nix`, then follow the game-mods skill from its step 4.

## What `shared/` settles

- `kit.bind`, for a mod that has earned a bind ([`BINDS.md`](../own-mods/skill/BINDS.md)), queues
  game-thread work only while its `ready` says so, since idle queued work can crash UE4SS (#1180).
  It fires on the exact combo, and the game still gets the key.
- A **part** is what a mod can lose on its own, named as the player would say it: "hiding", "tinting
  hidden recipes". `kit.try`, `kit.guard`, `kit.hookClass` and `kit.bind` take it first. Its first
  failure turns it off until the next launch, logs why, and shows "Recipe Hider: hiding is off, the
  game changed" as one of the game's own banners, once the player is in a world. `kit.off` does the
  same for a check of your own. A mod that writes to a save or sends something to a server uses one
  part name throughout, so any failure turns it off whole.
- A failure that isn't the game's doing, such as a full disk, goes through `kit.attempt`, which only logs it.
- `kit.hookClass` waits for a blueprint class to load; its hooks run after the original. A patch that
  renames the class itself goes unnoticed, since that looks like a menu not opened yet.
- `kit.config` reads `config.lua`, keeping the default for anything missing or broken. The list's
  `settings` keep a user's edits. Its second result reads the file again: call it when what the
  settings steer begins, such as a menu opening, so no timer runs. It returns true for a changed file,
  the moment to drop anything worked out from the settings; a missing, half-written or broken file
  changes nothing, and a value of the wrong type keeps the one before it.
- **Live or restart**: a setting is live when the mod looks it up at each use. One used once, at launch,
  such as a bind's combo, goes in `kit.config`'s second argument, and its comment in `config.lua` says it
  needs a restart. Recipe Hider's `smart`, `oneTime`, `highestRarity` and `upgrades` are live from the next
  bench opened; `hideKey` and `showKey` need a restart. Cage Walk-In has no settings.
- Universal Config Manager writes the file when you leave Options, and at every launch puts back the
  values set in it, over a hand edit.
- `store` with `kit.statePath(kit.worldId(object))` remembers things per world in the prefix, backed
  up by the list's `OwnMod-*` glob. A joined server may give no world id; those share `unknown`.

## Finding the game's names

The modding kit's headers predate v1.1. For names that are true of the installed build, unpack the
asset with `repak get` from `Pal-Windows.pak` and read it with the build's `.usmap` (Nexus 2854);
the blueprint's own bytecode shows which function fills what. A native function's name is plain text
in `Palworld-Win64-Shipping.exe`.
