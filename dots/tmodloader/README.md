# tmodloader

[tModLoader](https://www.tmodloader.net) mod packs, kept as a list of Steam
Workshop IDs. `modpacks-src/packs.txt` names each pack and its mods.
`modpacks-src/build.sh` turns that list into the pack folders tModLoader reads,
under `~/.local/share/Terraria/tModLoader/Mods/ModPacks/`. Those folders are
generated, so they stay out of the repo.

Packs split by who needs the mods. `Visuals` and `QOL-Client` are client-side,
so they work on any tModLoader server. `Visuals-Shared` and `QOL-Shared` must
be on the host and on every player. Vanilla multiplayer needs plain Terraria,
since tModLoader can't join a vanilla server.

## Worth stealing

- <a id="modpacks-from-ids"></a>**tModLoader mod packs from a list of workshop
  IDs.** Each pack's `install.txt` gets the IDs, which "View Mods in Mod
  Browser" downloads from. Its `enabled.json` gets the internal names, which
  only a downloaded `.tmod` reveals, so run the script again after downloading.
  "Enable only this List" then switches to one pack, and "Enable this List"
  adds another on top. [`build.sh`](.local/share/Terraria/tModLoader/modpacks-src/build.sh)
