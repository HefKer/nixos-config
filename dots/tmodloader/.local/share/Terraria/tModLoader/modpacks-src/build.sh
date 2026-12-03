#!/usr/bin/env bash
# Writes tModLoader mod packs (Mods/ModPacks/<name>/Mods/{enabled.json,install.txt}) from packs.txt.
# install.txt holds workshop IDs, which the pack's "View Mods in Mod Browser" downloads from;
# enabled.json holds internal names, which only a downloaded .tmod reveals. Rerun after downloading.
set -euo pipefail
here=$(dirname "$(readlink -f "$0")")
steam=${STEAM_ROOT:-$HOME/.local/share/Steam}
P=${TML_SAVE:-$HOME/.local/share/Terraria/tModLoader}/Mods/ModPacks
# The workshop folder sits in whichever Steam library holds tModLoader (app 1281930).
W=
for lib in "$steam" $(grep -oP '"path"\s*"\K[^"]+' "$steam/steamapps/libraryfolders.vdf"); do
  [ -d "$lib/steamapps/workshop/content/1281930" ] && { W=$lib/steamapps/workshop/content/1281930; break; }
done
[ -n "$W" ] || { echo "no tModLoader workshop folder in any Steam library" >&2; exit 1; }
grep -v '^#' "$here/packs.txt" | while read -r name ids; do
  [ -n "$name" ] || continue
  mkdir -p "$P/$name/Mods"
  names=(); missing=0
  for id in $ids; do
    t=$(ls "$W/$id"/*/*.tmod 2>/dev/null | head -1 || true)
    if [ -n "$t" ]; then names+=("$(basename "$t" .tmod)"); else missing=$((missing+1)); fi
  done
  printf '%s\n' $ids > "$P/$name/Mods/install.txt"
  printf '%s\n' "${names[@]}" | jq -R . | jq -s . > "$P/$name/Mods/enabled.json"
  echo "$name: ${#names[@]} named, $missing not downloaded yet"
done
