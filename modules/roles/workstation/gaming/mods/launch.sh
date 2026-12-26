# mods-launch CONFIG COMMAND...: runs COMMAND under the picked (else default) mod selection of CONFIG's game, or vanilla (ADR 0017).
shopt -s nullglob
cfg=$1
shift
get() { jq -r "$1" "$cfg"; }

game=$(get .game)
base=$(get .base)
install=$(get .install)
build=$(get .build)
mkdir -p "$base"
stamp_now=$(date +%Y%m%d-%H%M%S)

log() { echo "$(date -Is) $*" >>"$base/launch.log"; }
# Steam's runtime sets LD_LIBRARY_PATH/LD_PRELOAD to libraries that clash with notify-send.
notify() { (unset LD_LIBRARY_PATH LD_PRELOAD; notify-send -a mods "$(get .title)" "$1") >/dev/null 2>&1 || true; }

# Where an owned path lives for real: prefix paths under the Proton prefix, home paths under $HOME.
real_path() {
  case $1 in
  prefix) echo "${STEAM_COMPAT_DATA_PATH:-}/pfx/$2" ;;
  home) echo "$HOME/$2" ;;
  esac
}

# Keeps the newest 10 snapshots in $1, after adding one of the save paths given as root-relative pairs.
snapshot() {
  local dir=$1 root=$2
  shift 2
  [ $# -gt 0 ] || return 0
  mkdir -p "$dir"
  tar --zstd -C "$root" -cf "$dir/$stamp_now.tar.zst" --ignore-failed-read "$@" 2>>"$base/launch.log" ||
    log "snapshot into $dir failed"
  local old=("$dir"/*.tar.zst)
  # Names are timestamps, so the glob's order is oldest first.
  [ ${#old[@]} -le 10 ] || rm -f "${old[@]:0:${#old[@]}-10}"
}

refuse_test() {
  log "test refused: $1"
  exit 1
}

vanilla() {
  # A load test shows nothing on the user's screens and never opens the real saves, so it has no vanilla to fall back to.
  [ -z "$testing" ] || refuse_test "$1"
  log "vanilla: $1"
  shift
  local paths=()
  while IFS=$'\t' read -r in path; do
    real=$(real_path "$in" "$path")
    [ -e "$real" ] && paths+=("${real#/}")
  done < <(jq -r '.owned[] | select(.save) | [.in, .path] | @tsv' "$cfg")
  snapshot "$base/vanilla/snapshots" / "${paths[@]}"
  exec "$@"
}

sel=$(get .default) ignore='' testing=''
pick=${XDG_RUNTIME_DIR:-/run/user/$(id -u)}/mods/$game.pick
if [ -f "$pick" ]; then
  { read -r sel; read -r ignore; read -r testing || true; } <"$pick"
  # A test's pick never goes stale: Steam may hold its launch behind a dialog for longer, and it must not open on the user's screen.
  if [ -z "$testing" ] && [ $(($(date +%s) - $(stat -c %Y "$pick"))) -ge 300 ]; then
    sel=$(get .default) ignore=''
    log "stale pick ignored"
  fi
  rm -f "$pick"
fi
installed=$(grep -oP '"buildid"\s+"\K[0-9]+' "$(get .library)/appmanifest_$(get .appId).acf" 2>/dev/null || echo unknown)

# load-test pick: mods-test holds the lock while it waits, and has put throwaway copies of all this game writes in $base/.test.
if [ -n "$testing" ]; then
  if flock -n "$(dirname "$pick")/test.lock" true; then
    notify "A load test's launch arrived after the test ended, so nothing was started. Launch again to play."
    exit 1
  fi
  notify() { log "$1"; }
  real_base=$base base=$base/.test
  cfg=$base/config.json
  # The copies are cleared for the installed build, as the real dirs will be once the list is bumped to it.
  build=$installed
fi
log "launch, selection $sel${ignore:+ ($ignore)}${testing:+ ($testing)}"

[ "$sel" != vanilla ] || vanilla "picked" "$@"
tree=$(get ".selections[\"$sel\"] // empty")
[ -n "$tree" ] || {
  notify "No selection $sel: launching vanilla"
  vanilla "no selection $sel" "$@"
}

paused=$(jq -r --arg s "$sel" '.paused[$s] // empty' "$cfg")
if [ -n "$paused" ] && [ "$ignore" != ignore-build ] && [ -z "$testing" ]; then
  notify "$sel is paused: launching vanilla. $paused. Mods anyway: mods-pick $game $sel --ignore-build."
  vanilla "$sel paused: $paused" "$@"
fi

# Update guard: a build the mod list wasn't verified on launches vanilla.
if [ "$installed" != "$build" ] && [ "$ignore" != ignore-build ]; then
  notify "Build $installed isn't the verified $build: launching vanilla. Mods anyway: mods-pick $game $sel --ignore-build. Re-check the list with the game-mods skill."
  vanilla "build $installed, verified $build" "$@"
fi

if jq -e '[.owned[] | select(.in == "prefix")] | length > 0' "$cfg" >/dev/null &&
  [ ! -d "${STEAM_COMPAT_DATA_PATH:-}/pfx" ]; then
  notify "No Proton prefix yet: launching vanilla once to create it"
  vanilla "no prefix" "$@"
fi

dir=$base/$sel
layer=$dir/layer upper=$dir/upper work=$dir/work owned=$dir/owned
mkdir -p "$upper" "$owned"

# A writable dir written under another build is cleared, its settings kept.
if [ "$ignore" != ignore-build ]; then
  if [ -f "$dir/stamp" ] && [ "$(cat "$dir/stamp")" != "$build" ]; then
    log "writable dir stamped $(cat "$dir/stamp"), clearing for $build"
    tar --zstd -C "$upper" -cf "$dir/stale-$stamp_now.tar.zst" .
    stale=("$dir"/stale-*.tar.zst)
    [ ${#stale[@]} -le 3 ] || rm -f "${stale[@]:0:${#stale[@]}-3}"
    mapfile -t globs < <(jq -r '.settings[]' "$cfg")
    kept=$dir/kept
    rm -rf "$kept" && mkdir -p "$kept"
    while IFS= read -r f; do
      for g in "${globs[@]}"; do
        # shellcheck disable=SC2053 # $g is a glob on purpose
        if [[ ${f,,} == ${g,,} ]]; then
          install -D -m 644 "$upper/$f" "$kept/$f"
          break
        fi
      done
    done < <(cd "$upper" && find . -type f -printf '%P\n')
    rm -rf "$upper" && mv "$kept" "$upper"
  fi
  echo "$build" >"$dir/stamp"
fi

# overlayfs can't use store dirs, so the tree is copied once, renamed to the install dir's spelling where only case differs.
if [ "$(cat "$layer.src" 2>/dev/null)" != "$tree" ]; then
  log "layer from $tree"
  chmod -R u+w "$layer" 2>/dev/null || true
  rm -rf "$layer"
  cp -r --no-preserve=mode "$tree" "$layer"
  depth=1
  while :; do
    mapfile -t at < <(cd "$layer" && find . -mindepth "$depth" -maxdepth "$depth" -printf '%P\n')
    [ ${#at[@]} -gt 0 ] || break
    for rel in "${at[@]}"; do
      parent=$(dirname "$rel") name=${rel##*/}
      [ "$parent" != . ] || parent=
      [ ! -e "$install/$rel" ] && [ -d "$install/$parent" ] || continue
      match=
      for cand in "$install/${parent:+$parent/}"*; do
        c=${cand##*/}
        [ "${c,,}" = "${name,,}" ] && match=$c
      done
      if [ -n "$match" ] && [ "$match" != "$name" ] && [ ! -e "$layer/${parent:+$parent/}$match" ]; then
        mv "$layer/$rel" "$layer/${parent:+$parent/}$match"
      fi
    done
    depth=$((depth + 1))
  done
  echo "$tree" >"$layer.src"
fi

# Each owned path (saves, loader state) gets the selection's own copy, seeded once from vanilla's.
binds=()
[ -z "$testing" ] || binds+=(--ro-bind "$real_base" "$real_base" --bind "$base/prefix" "$STEAM_COMPAT_DATA_PATH")
save_paths=()
while IFS=$'\t' read -r in path isfile save; do
  real=$(real_path "$in" "$path") mine=$owned/$in/$path
  if [ ! -e "$mine" ]; then
    mkdir -p "$(dirname "$mine")"
    if [ -e "$real" ]; then
      cp -a "$real" "$mine"
      log "seeded $mine from $real"
    elif [ "$isfile" = true ]; then
      touch "$mine"
    else
      mkdir -p "$mine"
    fi
  fi
  if [ ! -e "$real" ]; then
    [ -z "$testing" ] || refuse_test "$real doesn't exist yet: launch the game once"
    mkdir -p "$(dirname "$real")"
    if [ "$isfile" = true ]; then touch "$real"; else mkdir -p "$real"; fi
  fi
  binds+=(--bind "$mine" "$real")
  [ "$save" != true ] || save_paths+=("$in/$path")
done < <(jq -r '.owned[] | [.in, .path, .file, .save] | @tsv' "$cfg")

# Loader state is rendered from the selection at every launch, so in-game changes don't last.
while IFS=$'\t' read -r in path src; do
  install -D -m 644 "$src" "$owned/$in/$path"
done < <(jq -r --arg s "$sel" '.state[$s][]? | [.in, .path, .source] | @tsv' "$cfg")

snapshot "$dir/snapshots" "$owned" "${save_paths[@]}"

# Workshop items are mod-list entries, so a selection doesn't see subscribed ones.
workshop=$(get .library)/workshop/content/$(get .appId)
if [ -d "$workshop" ]; then
  mkdir -p "$base/empty"
  binds+=(--bind "$base/empty" "$workshop")
fi

chmod -R u+rwx "$work" 2>/dev/null || true
rm -rf "$work" && mkdir -p "$work"
log "overlay $layer, upper $upper"
run=(bwrap --dev-bind / /
  --overlay-src "$install" --overlay-src "$layer" --overlay "$upper" "$work" "$install"
  "${binds[@]}")
[ -n "$testing" ] || exec "${run[@]}" -- "$@"

# The user's screens, sound and controllers are out of the test's reach; its display is a headless cage's.
runtime=${XDG_RUNTIME_DIR:-/run/user/$(id -u)}
for sock in "$runtime"/wayland-*[0-9] "$runtime"/niri.*.sock "$runtime"/pipewire-*[0-9r] /tmp/.X11-unix/X*; do
  run+=(--ro-bind /dev/null "$sock")
done
for dev in /dev/hidraw*; do run+=(--dev-bind /dev/null "$dev"); done
for d in "$runtime/pulse" /dev/snd /dev/input; do
  [ ! -d "$d" ] || run+=(--tmpfs "$d")
done
# Steam's preloads are for the game, not for the tools that start it.
game_env=()
for v in LD_PRELOAD LD_LIBRARY_PATH; do
  [ -z "${!v:-}" ] || game_env+=("$v=${!v}")
done
unset LD_PRELOAD LD_LIBRARY_PATH NIRI_SOCKET WAYLAND_DISPLAY DISPLAY
# mods-test may have given up while the copies were being prepared.
[ -e "$base/live" ] || refuse_test "the test ended before the game started"
# A scope holds every process of the run, so mods-test stops them all and nothing else; systemd does it if mods-test died.
# The inner sh stays as the parent: as cage's direct child, pressure-vessel doesn't find the X socket.
# shellcheck disable=SC2016 # the inner sh expands these, inside cage
exec systemd-run --user --scope --quiet --collect --unit=mods-test -p RuntimeMaxSec="$(cat "$base/limit")" -p TimeoutStopSec=10 -- \
  env WLR_BACKENDS=headless WLR_LIBINPUT_NO_DEVICES=1 cage -- \
  sh -c 'echo "$WAYLAND_DISPLAY" >"$0"; "$@"; exit $?' "$base/display" \
  "${run[@]}" -- env "${game_env[@]}" "$@" >>"$base/game.log" 2>&1
