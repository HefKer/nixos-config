# Palworld (UE4SS Lua)

Mods live in `~/nixos/pkgs/pal-mods`; its `README.md` has the steps, the shared code and how to
find the game's names. Installing one, and its test mark, follow the `game-mods` skill in `~/nixos`.

- **Start**: `pkgs/pal-mods/new-mod MyMod`.
- **Settings**: `config.lua` through `kit.config`, read at launch. There is no standard screen; a
  manager that reads files is on trial (HefKer/nixos-issues#515). Nested lists stay file-only.
- **State**: `store` at `kit.statePath`.
- **Breaking**: `kit.try`, `kit.guard` and `kit.hookClass` turn a part off and log it once. The
  on-screen notice is HefKer/nixos-issues#514; until it lands, say in the hand-back that a break
  shows only in `UE4SS.log`.
- **Binds**: `kit.bind`. UE4SS fires on an exact modifier match, and the game still gets the key.
- **Tests**: `test.lua` runs the real `main.lua` against `tests/fake.lua`.
