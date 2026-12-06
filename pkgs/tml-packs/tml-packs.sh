# Downloads every mod packs.txt names with anonymous steamcmd, links the build matching the installed
# tModLoader into Mods/ (which tModLoader loads like a workshop item), and writes each pack's
# Mods/ModPacks/<name>/Mods/{enabled.json,install.txt}. No Steam subscription or client involved.
shopt -s nullglob
save=${TML_SAVE:-$HOME/.local/share/Terraria/tModLoader}
packs=$save/modpacks-src/packs.txt
mods=$save/Mods
dl=$HOME/.local/share/tml-workshop
content=$dl/steamapps/workshop/content/1281930
steam=${STEAM_ROOT:-$HOME/.local/share/Steam}

# The tModLoader build, e.g. 2026.10: each workshop item keeps one folder per build it targets.
tml=9999.0
for lib in "$steam" $(grep -oP '"path"\s*"\K[^"]+' "$steam/steamapps/libraryfolders.vdf" 2>/dev/null); do
  dll=$lib/steamapps/common/tModLoader/tModLoader.dll
  [ -f "$dll" ] || continue
  v=$(grep -aoP -m1 '\+\K\d{4}\.\d+(?=\.\d+\.\d+\|)' "$dll") || true
  [ -n "$v" ] && { tml=$v; break; }
done

# Newest folder not newer than $tml, else the oldest one there is.
newer() { [ "$(printf '%s\n' "$1" "$2" | sort -V | tail -1)" = "$1" ]; }
pick() {
  local v best='' oldest=''
  for v in "$content/$1"/*/; do
    v=$(basename "$v")
    [ -z "$oldest" ] || newer "$oldest" "$v" && oldest=$v
    [ "$v" = "$tml" ] || ! newer "$v" "$tml" || continue
    [ -z "$best" ] || newer "$v" "$best" && best=$v
  done
  local t=("$content/$1/${best:-$oldest}"/*.tmod)
  [ -z "$oldest" ] || ((${#t[@]} == 0)) || echo "${t[0]}"
}

# `tml-packs hold ID...` prints held.txt lines for the builds now linked, to paste there.
if [ "${1:-}" = hold ]; then
  shift
  for id in "$@"; do
    f=$(pick "$id")
    [ -n "$f" ] || { echo "$id: not downloaded" >&2; continue; }
    echo "$id $(sha256sum "$f" | cut -c1-12) $(basename "$f" .tmod): why"
  done
  exit
fi

mkdir -p "$mods"
exec 9>"$dl/.lock"
flock -n 9 || { echo "tml-packs is already running" >&2; exit 0; }
if pgrep -f tModLoader.dll >/dev/null; then
  echo "tModLoader is running; run tml-packs after closing it" >&2
  exit 0
fi

# A pack's @Name stands for the IDs of the earlier pack Name.
declare -A pack
order=()
while read -r name ids; do
  [[ -z $name || $name == \#* ]] && continue
  out=()
  for id in $ids; do
    if [[ $id == @* ]]; then
      read -ra inc <<<"${pack[${id#@}]?unknown pack ${id#@} in $name}"
      out+=("${inc[@]}")
    else
      out+=("$id")
    fi
  done
  pack[$name]=${out[*]}
  order+=("$name")
done <"$packs"
declare -A seen
all=()
for name in "${order[@]}"; do
  read -ra ids <<<"${pack[$name]}"
  for id in "${ids[@]}"; do [ -n "${seen[$id]:-}" ] || { seen[$id]=1; all+=("$id"); }; done
done

args=(+force_install_dir "$dl" +login anonymous)
for id in "${all[@]}"; do args+=(+workshop_download_item 1281930 "$id"); done
# steamcmd gets its own HOME: given the real one, it follows ~/.steam/steam into the Steam client's
# root and rewrites its libraryfolders.vdf with only its own folder, dropping every other library.
HOME=$dl/home steamcmd "${args[@]}" +quit || echo "steamcmd exited $?; checking what it downloaded" >&2

declare -A modname keep file
for id in "${all[@]}"; do
  f=$(pick "$id")
  [ -n "$f" ] || continue
  n=$(basename "$f" .tmod)
  modname[$id]=$n
  file[$id]=$f
  keep[$n]=1
  if [ -e "$mods/$n.tmod" ] && [ ! -L "$mods/$n.tmod" ]; then
    echo "$n: Mods/$n.tmod is your own file, left in place" >&2
  else
    ln -sfn "$f" "$mods/$n.tmod"
  fi
done
for l in "$mods"/*.tmod; do
  [[ -L $l && $(readlink "$l") == "$content"/* ]] || continue
  [ -n "${keep[$(basename "$l" .tmod)]:-}" ] || rm "$l"
done

# held.txt: a mod stays out of the packs while its linked build is the one held; @ID follows ID's hold.
declare -A held
deps=()
while read -r id build why; do
  [[ -z $id || $id == \#* ]] && continue
  if [[ $build == @* ]]; then
    deps+=("$id ${build#@}")
  elif [ -n "${file[$id]:-}" ] && [ "$(sha256sum "${file[$id]}" | cut -c1-12)" = "$build" ]; then
    held[$id]=1
  else
    msg="${modname[$id]:-$id} is no longer at its held build, so the hold lapsed and it's back in its packs; delete its held.txt line ($why)"
    echo "$msg" >&2
    notify-send -a tml-packs "tModLoader mod unheld" "$msg" 2>/dev/null || true
  fi
done < <(cat "$save/modpacks-src/held.txt" 2>/dev/null)
for d in "${deps[@]}"; do
  read -r id lib <<<"$d"
  [ -z "${held[$lib]:-}" ] || held[$id]=1
done

for name in "${order[@]}"; do
  read -ra ids <<<"${pack[$name]}"
  mkdir -p "$mods/ModPacks/$name/Mods"
  names=()
  missing=()
  heldnames=()
  for id in "${ids[@]}"; do
    if [ -n "${held[$id]:-}" ]; then
      heldnames+=("${modname[$id]:-$id}")
    elif [ -n "${modname[$id]:-}" ]; then
      names+=("${modname[$id]}")
    else
      missing+=("$id")
    fi
  done
  printf '%s\n' "${ids[@]}" >"$mods/ModPacks/$name/Mods/install.txt"
  printf '%s\n' "${names[@]}" | jq -R . | jq -s . >"$mods/ModPacks/$name/Mods/enabled.json"
  echo "$name: ${#names[@]} mods${heldnames:+, held: ${heldnames[*]}}${missing:+, failed to download: ${missing[*]}}"
done
