# Our own Sun Haven mods

BepInEx 5 plugins in C#, one folder each under `mods/`: `<Name>.cs` is the plugin, `Test.cs` its
tests, and a `.txt` beside them goes inside the DLL. The build adds `shared/Parts.cs` to each plugin, which turns a broken part off and tells the player, and
`shared/Vanilla.cs`, the game's own button and text look for whatever a mod adds to a window;
`shared/Farms.cs` and `shared/Stock.cs`, what the chests of every farm hold,
`shared/Slots.cs` and `shared/Supply.cs`, items in and out of them, `shared/Works.cs`, what the stations are making,
`shared/Present.cs`, what stands around the player, without `FindObjectsOfType`, which stops the game for some 20 ms each time,
`shared/Gates.cs`, the mine's gates, `shared/Totems.cs`, what totems and scarecrows do, `shared/Sheet.cs`, a window with a list, `shared/Switches.cs`, the crafting window's switches, and
`shared/Recipes.cs`, every recipe. A `.txt` in `shared/` goes inside each DLL
whose own code names it. `shared/Testing.cs` goes to each test. It fails if a test does. MIT licensed.

What a mod may bind, offer as an option, log and test is in the
[`own-mods`](../own-mods/skill/SKILL.md) skill.

The game's DLLs aren't ours to publish, so a mod compiles against `standin/`: the few game and Unity
classes it uses, with the same names. At run time the game's own answer to those names.

1. Decompile the game with `ilspycmd -p -o out "<Managed>/SunHaven.Core.dll"` and find what to patch.
2. Add what the mod touches to `standin/`, copied in name, visibility and behaviour.
3. `git add pkgs/sun-haven-mods && nix build .#sun-haven-mods --no-link -L` compiles and tests every mod.
4. `pkgs/sun-haven-mods/check-names` compares the built mods with the installed game: a name or struct the stand-in
   got wrong passes the tests and fails in game. Names looked up as text it can't see; those are logged at load.
5. After a game update, `mods/QuestGuide/make-places out` writes Quest Guide's place list anew from the
   decompiled code of step 1 and the installed game, and `shared/make-chests` the list of
   furniture that is a plain chest. `shared/make-recipes out` writes every recipe, station and tool, and what is safe to sell;
   it needs 9 GB of memory.
6. Add an entry with `own = "<Name>"` to `sun-haven.nix`, then follow the game-mods skill from its step 4.
