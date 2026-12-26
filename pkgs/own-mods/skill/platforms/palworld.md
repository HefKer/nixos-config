# Palworld (UE4SS Lua)

Mods live in `~/nixos/pkgs/pal-mods`; its `README.md` has the steps, the shared code and how to
find the game's names. Installing one, and its test mark, follow the `game-mods` skill in `~/nixos`.

- **Start**: `pkgs/pal-mods/new-mod MyMod`.
- **Settings**: `config.lua` through `kit.config`, re-read when the menu they affect opens; binds need a
  restart. The screen is Universal Config Manager's Mod Configs tab; a value set there is written back over
  hand edits at every launch. Nested lists stay file-only.
- **State**: `store` at `kit.statePath`.
- **Breaking**: name the mod's parts in the player's words; `kit.try`, `kit.guard`, `kit.hookClass`
  and `kit.bind` turn a failing one off and tell the user on screen, the reason in `UE4SS.log`.
- **Binds**: `kit.bind`. UE4SS fires on an exact modifier match, and the game still gets the key.
- **Tests**: `test.lua` runs the real `main.lua` against `tests/fake.lua`.
