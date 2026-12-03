# tmodloader

[tModLoader](https://www.tmodloader.net) mod packs, kept as a list of Steam
Workshop IDs. `modpacks-src/packs.txt` names each pack and its mods.
`tml-packs` ([`pkgs/tml-packs/`](../../pkgs/tml-packs/)) downloads every listed
mod with anonymous steamcmd into `~/.local/share/tml-workshop`, links each
`.tmod` into `~/.local/share/Terraria/tModLoader/Mods/`, and writes the pack
folders under `Mods/ModPacks/`. A daily user timer reruns it, so mods stay
updated without a Steam subscription. Those folders are generated, so they stay
out of the repo.

Packs split by who needs the mods. `Visuals` and `QOL-Client` are client-side,
so they work on any tModLoader server. `Visuals-Shared` and `QOL-Shared` must
be on the host and on every player. Vanilla multiplayer needs plain Terraria,
since tModLoader can't join a vanilla server.

`Calamity`, `Calamity-Hard`, `Content` and `Anime` are standalone playthroughs:
switch to one with "Enable only this List" rather than stacking it on the
others.

## Worth stealing

- <a id="modpacks-from-ids"></a>**tModLoader mod packs from a list of workshop
  IDs, without subscribing.** steamcmd downloads Workshop items anonymously, and
  tModLoader loads any `.tmod` in its `Mods/` folder, picking the build that
  matches its version. So the script links the right build of each mod there and
  writes each pack's `enabled.json` from the downloaded names. "Enable only this
  List" then switches to one pack, and "Enable this List" adds another on top.
  [`tml-packs.sh`](../../pkgs/tml-packs/tml-packs.sh)
