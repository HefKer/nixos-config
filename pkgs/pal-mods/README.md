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
- `kit.hookClass` waits for a blueprint class to load; its hooks run after the original.
- `kit.try` and `kit.guard` log a failure once and carry on: a mod that can't read the game leaves
  the game as it was.
- `kit.config` reads `config.lua`, keeping the default for anything missing or broken. The list's
  `settings` keep a user's edits.
- `store` with `kit.statePath(kit.worldId(object))` remembers things per world in the prefix, backed
  up by the list's `OwnMod-*` glob. A joined server may give no world id; those share `unknown`.

## Finding the game's names

The modding kit's headers predate v1.1. For names that are true of the installed build, unpack the
asset with `repak get` from `Pal-Windows.pak` and read it with the build's `.usmap` (Nexus 2854);
the blueprint's own bytecode shows which function fills what.
