# mods-test GAME SELECTION [--from FLAKE] [--dry-run]: starts SELECTION through Steam on a screen nobody sees, as far as the main menu, then stops it.
# --from tests FLAKE's mod list instead of the installed system's; --dry-run never starts the game, only proves which files it would see.
shopt -s nullglob globstar

usage() {
  echo "usage: mods-test GAME SELECTION [--from FLAKE] [--dry-run]; games and selections: $(jq -r 'to_entries[] | select(.value.loadTest) | "\(.key): \(.value.selections | join(" "))"' "$MODS_GAMES" | paste -sd ';')" >&2
  exit 2
}
die() {
  echo "mods-test: $*" >&2
  exit 1
}

[ $# -ge 2 ] || usage
game=$1 sel=$2 from='' dry=''
shift 2
while [ $# -gt 0 ]; do
  case $1 in
  --from) from=${2:-} && [ -n "$from" ] || usage && shift 2 ;;
  --dry-run) dry=1 && shift ;;
  *) usage ;;
  esac
done
app=$(jq -r --arg g "$game" '.[$g] | select(. and .loadTest) | .appId' "$MODS_GAMES")
[ -n "$app" ] || usage

wrapper=/var/lib/steam-config-nix/apps/$app/wrapper
# The first store path in FILE ending in NAME.
in_wrapper() { grep -oE "/nix/store/[^ ]*$2" "$1" | head -1; }
if [ -n "$from" ]; then
  built=$(nix build --no-link --print-out-paths "$from#nixosConfigurations.$(uname -n).config.programs.steam.config.apps.\"$app\".wrapper.package")
  cfg=$(in_wrapper "$built/bin/steam-app-wrapper-$app" "-mods-$game.json")
else
  cfg=$(jq -r --arg g "$game" '.[$g].json' "$MODS_GAMES")
fi
get() { jq -r "$1" "$cfg"; }
[ -n "$(get ".selections[\"$sel\"] // empty")" ] || usage

base=$(get .base) prefix=$(get .prefix) install=$(get .install)
t=$base/.test
runtime=${XDG_RUNTIME_DIR:-/run/user/$(id -u)}
pick=$runtime/mods/$game.pick
unit=mods-test.scope
out=${XDG_STATE_HOME:-$HOME/.local/state}/mods-test/$game-$sel
loader_log=$(get .loadTest.log) crashes=$(get '.loadTest.crashes // empty')

active() { systemctl --user is-active --quiet "$unit"; }
scoped() { grep -qs "/$unit" "/proc/$1/cgroup"; }
# Our own launch before its scope exists: Steam's install scripts run in this game's prefix first.
ours() { [ -n "${launched:-}" ] && { scoped "$1" || tr '\0' '\n' 2>/dev/null <"/proc/$1/environ" | grep -qE "^(STEAM_COMPAT_DATA_PATH|WINEPREFIX)=.*/compatdata/$app(/|$)"; }; }
# Prints the games running that aren't this test's: by Steam's launcher, by Wine, and by window.
other_games() {
  local pid
  for pid in $(pgrep -u "$(id -u)" -x 'reaper|wineserver'); do
    ours "$pid" || echo "$(ps -o comm= -p "$pid" || true) (pid $pid)"
  done
  niri msg -j windows | jq -r '.[] | select((.app_id // "") | test("^(steam_app_.*|osu!|Minecraft.*|gamescope|Stardew Valley|dotnet|io\\.mgba\\.mGBA|net\\.kuribo64\\.melonDS)$")) | "window \(.app_id) \(.title)"'
}
steam_windows() { niri msg -j windows | jq -c '[.[] | select((.app_id // "") | test("^steam"))]'; }
# The real paths each selection keeps a copy of.
owned_paths() { jq -r --arg home "$HOME" '.prefix as $p | .owned[] | (if .in == "home" then $home else $p + "/pfx" end) + "/" + .path' "$cfg"; }

# Everything the test must leave alone: saves, shared game config, the install and each selection's dirs, by size and change times, which no write can keep.
fingerprint() {
  local paths=("$install") p
  while IFS= read -r p; do paths+=("$p"); done < <(owned_paths)
  local IFS=
  while read -r p; do
    # shellcheck disable=SC2206 # the glob is meant to expand
    paths+=("$prefix/pfx/"$p)
  done < <(jq -r '.config[]' "$cfg")
  find "$base" -mindepth 1 \( -path "$t" -o -path '*/work' \) -prune -o -printf '%p %y %m %s %T@ %C@\n' | sort
  find "${paths[@]}" -printf '%p %y %m %s %T@ %C@\n' 2>/dev/null | sort -u || true
}

mkdir -p "$runtime/mods"
exec 9>"$runtime/mods/test.lock"
flock -n 9 || die "another load test is running"

our_pick() { [ "$(sed -n 3p "$pick" 2>/dev/null)" = "load test" ]; }
check_idle() {
  local running
  running=$(other_games) || die "can't list windows, so can't tell what is on the screens"
  [ -z "$running" ] || die "a game is running, not testing:"$'\n'"$running"
  [ ! -f "$pick" ] || die "$game has a pick waiting for its next launch"
}
# Left by an earlier test whose launch never came.
if our_pick; then rm -f "$pick"; fi
check_idle
if [ -z "$dry" ]; then
  pgrep -u "$(id -u)" -x steam >/dev/null || die "Steam isn't running, and starting it would open its window: start it first"
  [ "$(systemctl show -P ActiveState "steam-config-patcher@$(id -un).service")" != active ] ||
    die "a rebuild's Steam config waits for Steam to close: restart Steam first"
  # An older launcher would start the game on the user's screen, with the real saves.
  grep -qs '^# load-test pick' "$(in_wrapper "$wrapper" /bin/mods-launch)" ||
    die "the installed launch wrapper doesn't know load tests yet: rebuild first"
fi

wipe() {
  chmod -R u+rwX "$t" 2>/dev/null || true
  rm -rf "$t"
}
finish() {
  local code=$?
  trap - EXIT INT TERM HUP
  # Every step runs whatever the ones before it did, so the copies always go.
  set +e
  rm -f "$t/live"
  if active; then systemctl --user stop "$unit" || true; fi
  # A launch Steam still holds (behind a dialog) finds this pick and refuses, instead of opening on the user's screen.
  if our_pick && [ -z "${requested:-}" ]; then rm -f "$pick"; fi
  if [ -f "$t/before" ]; then
    mkdir -p "$out"
    for f in launch.log game.log; do [ ! -f "$t/$f" ] || cp "$t/$f" "$out/"; done
    [ ! -f "$t/$sel/upper/$loader_log" ] || cp "$t/$sel/upper/$loader_log" "$out/loader.log"
    if [ -n "$crashes" ] && [ -d "$t/prefix/pfx/$crashes" ]; then
      find "$t/prefix/pfx/$crashes" -mindepth 1 -maxdepth 1 -newer "$t/before" -exec cp -r -t "$out" {} +
    fi
    fingerprint >"$t/after"
    if diff "$t/before" "$t/after" >"$out/changed"; then
      echo "real files: unchanged ($(wc -l <"$t/before") checked)"
    else
      echo "REAL FILES CHANGED during the test, see $out/changed"
      code=1
    fi
    echo "logs: $out"
  fi
  # A launch that passed its last check just as the test ended.
  if active; then systemctl --user stop "$unit"; fi
  wipe
  exit "$code"
}
trap finish EXIT
trap 'exit 130' INT TERM HUP

rm -rf "$out"
wipe
mkdir -p "$t/$sel"
cp "$cfg" "$t/config.json"
for f in layer layer.src upper owned stamp; do
  [ ! -e "$base/$sel/$f" ] || cp -a --reflink=auto "$base/$sel/$f" "$t/$sel/"
done
cp -a --reflink=auto "$prefix" "$t/prefix"
# The last launch's log would read as this one's.
previous=$t/previous.log
if [ -f "$t/$sel/upper/$loader_log" ]; then mv "$t/$sel/upper/$loader_log" "$previous"; else : >"$previous"; fi
limit=300
echo "$limit" >"$t/limit"
touch "$t/live"
fingerprint >"$t/before"

# Copying took a while, so the user may have started something; a pick of theirs is never overwritten.
check_idle
write_pick() { (set -o noclobber && printf '%s\n\nload test\n' "$sel" >"$pick") 2>/dev/null || die "$game was just picked for a launch"; }

if [ -n "$dry" ]; then
  # The stand-in for the game writes to each place the game could, and prints what it was given.
  write_pick
  launched=1
  # shellcheck disable=SC2016 # expanded inside the sandbox
  probe='echo "display $DISPLAY $WAYLAND_DISPLAY"
    for p in "$@"; do
      findmnt -no TARGET,SOURCE,FSTYPE -T "$p"
      if [ -d "$p" ]; then echo probe >"$p/mods-test-probe" && echo "  wrote $p/mods-test-probe"; fi
    done
    echo probe-done'
  mapfile -t owned < <(owned_paths)
  STEAM_COMPAT_DATA_PATH=$prefix "$MODS_LAUNCH" "$cfg" sh -c "$probe" probe \
    "$install" "$prefix" "${owned[@]}" "$base" "$runtime"/wayland-*[0-9] "$runtime"/pipewire-0 "$runtime/pulse" 9>&- || true
  cat "$t/launch.log" "$t/game.log" 2>/dev/null | grep -vE '\[(INFO|ERROR)\] \[' || true
  grep -q '^probe-done' "$t/game.log" 2>/dev/null || die "the dry run never reached the game's command"
  exit 0
fi

# requested: Steam was asked and hasn't started the wrapper yet; taken: the wrapper has read the pick.
windows=$(steam_windows)
# Ends the run when the user starts a game or anything of this launch shows on their screens.
watch_user() {
  local new games
  new=$(steam_windows | jq -r --argjson old "$windows" '($old | map(.id)) as $ids | .[] | select(.id | IN($ids[]) | not) | "\(.app_id) \(.title)"')
  [ -z "$new" ] || die "FAIL: a window opened on the user's screens, so the test stopped: $new"
  games=$(other_games)
  [ -z "$games" ] || die "stopped: the user started a game: $games"
  if [ -n "${taken:-}" ] && [ -f "$pick" ]; then die "stopped: the user picked a launch of $game"; fi
}
log=$t/$sel/upper/$loader_log
show_errors() {
  # Numbers differ on every launch, so lines are compared without them.
  local norm='s/^\[[^]]*\] *//; s/[0-9]+/N/g'
  echo "errors the last real launch's log doesn't have:"
  { grep -iE 'error|fail|fatal|exception' "$log" 2>/dev/null || true; } | sed -E "$norm" | sort -u |
    comm -23 - <(sed -E "$norm" "$previous" | sort -u) | cut -c1-300 | sed 's/^/  /'
}

write_pick
launched=1 requested=1
steam "steam://rungameid/$app" >/dev/null 2>&1 9>&- &
for ((i = 0; ; i++)); do
  watch_user
  if [ -z "${taken:-}" ] && [ ! -f "$pick" ]; then taken=1 requested=''; fi
  if active; then break; fi
  if [ "$i" -ge 120 ]; then
    cat "$t/launch.log" 2>/dev/null || true
    die "FAIL: Steam didn't start the game in 2 minutes; a dialog may be waiting in Steam"
  fi
  sleep 1
done

ready=$(get .loadTest.ready) seen=''
for ((i = 0; ; i++)); do
  watch_user
  if ! active; then
    show_errors
    tail -n 5 "$log" "$t/game.log" 2>/dev/null || true
    [ -z "$seen" ] || die "FAIL: the game stopped after reaching the main menu"
    die "FAIL: the game stopped before the main menu"
  fi
  if [ -z "$seen" ] && grep -qE "$ready" "$log" 2>/dev/null; then seen=$i; fi
  # Twenty seconds in the menu, for a crash on its first frames.
  if [ -n "$seen" ] && [ $((i - seen)) -ge 20 ]; then break; fi
  if [ -z "$seen" ] && [ "$i" -ge 180 ]; then break; fi
  sleep 1
done
mkdir -p "$out"
WAYLAND_DISPLAY=$(cat "$t/display") timeout 10 grim "$out/screen.png" || echo "no screenshot"
show_errors
[ -n "$seen" ] || die "FAIL: no main menu after 3 minutes"
if [ -n "$crashes" ] && [ -n "$(find "$t/prefix/pfx/$crashes" -mindepth 1 -maxdepth 1 -newer "$t/before" 2>/dev/null)" ]; then
  die "FAIL: the game wrote a crash dump"
fi
echo "PASS: $game $sel reached the main menu and stayed up; look at $out/screen.png and the errors above"
