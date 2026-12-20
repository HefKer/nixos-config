# Starting a game's mod list

A mod list deploys over the game's install dir. A game whose mods live elsewhere (in the
Proton prefix's Documents, or managed by a launcher of its own like tModLoader or Prism)
goes back to the user with where its mods go, before any file is written.

Read the game's profile in [`games/`](games/) first, if it has one: its app id, roots,
loader, where settings live, sides, and what blocks it today. A blocker it names goes back
to the user before any file is written.

1. **Find the app id**: `grep -l '"name".*<Game>' /games/steam/steamapps/appmanifest_*.acf ~/.local/share/Steam/steamapps/appmanifest_*.acf`.
2. **Find the roots**: the top-level folders of the install dir that mods unpack into (on
   Cyberpunk: `archive`, `bin`, `engine`, `mods`, `r6`, `red4ext`), from the game's modding
   wiki and its script extender's install notes. Done when every mod researched for the game
   lands under one of them.
3. **Write `modules/roles/workstation/gaming/mods/<game>.nix`** in the shape of
   `palworld.nix`: `appId`, `title`, `install` (its folder under `steamapps/common`), `build`
   (step 1's buildid, the verified build), `roots`, `settings` globs, `owned` save paths
   and `config` globs (the game's own settings in the prefix, shared by every selection
   and only backed up) from the profile, the `selections` the user wants (sides and types each) and their
   `default`, and the mods. Add it to `lists` in that folder's `default.nix`, then return to SKILL.md step 3.
