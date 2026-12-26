# mods-build-alert CONFIG: notifies once per installed build of CONFIG's game that isn't its mod list's verified one; the last reported build is kept in $XDG_STATE_HOME.
cfg=$1
get() { jq -r "$1" "$cfg"; }

build=$(get .build)
state=${XDG_STATE_HOME:-$HOME/.local/state}/mods-build-alert/$(get .game)

# No manifest, or build 0 while a first install downloads: nothing installed to compare.
installed=$(grep -oP '"buildid"\s+"\K[0-9]+' "$(get .library)/appmanifest_$(get .appId).acf" 2>/dev/null || true)
case $installed in "" | 0) exit 0 ;; esac

if [ "$installed" = "$build" ]; then
  rm -f "$state"
  exit 0
fi
[ "$(cat "$state" 2>/dev/null || true)" != "$installed" ] || exit 0

# Written before the send, so an unwritable state dir can't repeat the alert on every retry; moved into place after it, so a failed send is retried.
mkdir -p "$(dirname "$state")"
echo "$installed" >"$state.new"
notify-send -a mods "$(get .title)" "Updated to build $installed (verified $build): mods launch vanilla until the list is re-checked with the game-mods skill."
mv -f "$state.new" "$state"
