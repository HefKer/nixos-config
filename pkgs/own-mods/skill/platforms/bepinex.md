# Unity games on BepInEx 5 (C#)

Sun Haven's plugins live in `~/nixos/pkgs/sun-haven-mods`; its `README.md` has the steps. Installing
one, and its test mark, follow the `game-mods` skill in `~/nixos`.

- **Start**: copy `mods/ShorterAnimations`, with a new `Id`. The `Id` names the settings file, so it stays.
- **Settings**: `Config.Bind`, read through its entry at each use, so a change applies at once.
  `AcceptableValueRange` clamps, and a broken value becomes the default. The screen is
  ConfigurationManager's, on F1.
- **Breaking**: `shared/Parts.cs`. One Harmony patch group per part, looked up at load through `Parts.Need`. A missing name or
  a throwing patch turns off its part, lets the game's own method run, logs, and shows one notification.
- **Tests**: `Test.cs` runs the real plugin under Mono with the real BepInEx and Harmony, against
  `standin/`, the game's classes cut to what the mods touch. A stand-in only repeats what was read in
  the decompiled game, so run `check-names` against the installed one before handing a mod over.
