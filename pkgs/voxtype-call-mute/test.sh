# Usage: bash test.sh SCRIPT; runs mute, restore and watch against stub pw-dump, wpctl and voxtype that keep their state in files.
set -euo pipefail
script=$1
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin"
export XDG_RUNTIME_DIR=$work/run FAKE=$work/fake PATH=$work/bin:$PATH

cat >"$work/bin/pw-dump" <<'STUB'
#!/usr/bin/env bash
# --monitor prints each line of $FAKE/graph, "sleep N" lines pausing, then stays open as the real one does.
if [ "${1-}" = --monitor ]; then
  while read -r line; do
    case $line in sleep*) $line ;; *) echo "$line" ;; esac
  done < <(cat "$FAKE/graph" 2>/dev/null)
  [ -e "$FAKE/graph-ends" ] || exec sleep 6
  exit 0
fi
[ -e "$FAKE/down" ] && exit 1
if [ -e "$FAKE/absent" ]; then echo '[]'; exit 0; fi
echo '[{"id":7,"type":"PipeWire:Interface:Node","info":{"props":{"node.name":"other"}}},
  {"id":44,"type":"PipeWire:Interface:Node","info":{"props":{"node.name":"soundboard-pass.out"}}}]'
STUB
cat >"$work/bin/wpctl" <<'STUB'
#!/usr/bin/env bash
[ "$2" = 44 ] || exit 1
case $1 in
  get-volume) if [ "$(cat "$FAKE/muted")" = 1 ]; then echo "Volume: 1.00 [MUTED]"; else echo "Volume: 1.00"; fi ;;
  set-mute) echo "$3" >"$FAKE/muted"; echo "mute $3" >>"$FAKE/log" ;;
esac
STUB
# Prints each line of $FAKE/states 0.5s apart, "sleep N" lines pausing longer, then exits as status --follow does when it is killed.
cat >"$work/bin/voxtype" <<'STUB'
#!/usr/bin/env bash
while read -r line; do
  case $line in
    sleep*) $line ;;
    *) echo "state $line" >>"$FAKE/log"; echo "$line"; sleep 0.5 ;;
  esac
done <"$FAKE/states"
STUB
chmod +x "$work/bin/"*
# The build sandbox has no /usr/bin/env.
sed -i "1s|.*|#!$BASH|" "$work/bin/"*

# Starts a scenario in directories of its own, so the scenarios can run at the same time.
setup() {
  local dir
  dir=$(mktemp -d "$work/case.XXXXXX")
  FAKE=$dir/fake XDG_RUNTIME_DIR=$dir/run
  mkdir -p "$FAKE" "$XDG_RUNTIME_DIR"
  echo "$1" >"$FAKE/muted"
  : >"$FAKE/log"
}
check() {
  if [ "$2" != "$3" ]; then
    echo "FAIL $1: got '$2', want '$3'"
    touch "$work/failed"
  fi
}
muted() { check "$1" "$(cat "$FAKE/muted")" "$2"; }
log() { check "$1" "$(paste -sd, "$FAKE/log")" "$2"; }
run() { bash -euo pipefail "$script" "$@"; }
# The Claude app's capture stream, its playback stream, and another app's capture stream.
node() { echo "[{\"id\":$1,\"type\":\"PipeWire:Interface:Node\",\"info\":{\"props\":{\"media.class\":\"$2\",\"application.name\":\"$3\"}}}]"; }
gone() { echo "[{\"id\":$1,\"info\":null}]"; }
mutes() { check "$1" "$(grep ^mute "$FAKE/log" | paste -sd,)" "$2"; }

(
  setup 0
  run mute
  muted "mute mutes" 1
  run mute
  run restore
  muted "restore unmutes" 0
  run restore
  log "restore twice is a no-op" "mute 1,mute 1,mute 0"
) &

(
  setup 1
  run mute
  run restore
  muted "the user's own mute stays" 1
  log "the user's own mute is never touched" ""
) &

(
  setup 0
  run mute
  echo 0 >"$FAKE/muted"
  run restore
  log "unmuted meanwhile, restore leaves it" "mute 1"
) &

(
  setup 0
  run mute
  touch "$FAKE/down"
  if run restore 2>/dev/null; then check "restore fails while PipeWire is down" ok fail; fi
  rm "$FAKE/down"
  run restore
  muted "restore after PipeWire is back unmutes" 0
) &

(
  setup 0
  touch "$FAKE/absent"
  run mute 2>/dev/null
  run restore
  check "no node, no marker left" "$(ls "$XDG_RUNTIME_DIR")" ""
  rm "$FAKE/absent"
) &

# Typed and no-speech dictations both pass through transcribing back to idle; cancel goes straight to idle.
(
  setup 0
  printf '%s\n' idle recording transcribing idle recording idle >"$FAKE/states"
  run watch 2>/dev/null || true
  log "watch mutes per dictation" "state idle,state recording,mute 1,state transcribing,state idle,mute 0,state recording,mute 1,state idle,mute 0"
) &

(
  setup 0
  printf '%s\n' recording stopped >"$FAKE/states"
  run watch 2>/dev/null || true
  muted "a stopped daemon unmutes" 0
) &

(
  setup 0
  printf '%s\n' recording >"$FAKE/states"
  if run watch 2>/dev/null; then check "watch fails when status ends" ok fail; fi
  muted "status ending mid-dictation unmutes" 0
) &

(
  setup 0
  printf '%s\n' recording "sleep 2.5" transcribing recording >"$FAKE/states"
  run watch 1 2>/dev/null || true
  log "a hung dictation unmutes after the limit, and stays so until idle" "state recording,mute 1,mute 0,state transcribing,state recording"
) &

(
  setup 1
  printf '%s\n' recording idle >"$FAKE/states"
  run watch 2>/dev/null || true
  muted "watch leaves the user's own mute" 1
) &

# Left behind by a watcher killed mid-dictation.
(
  setup 0
  run mute
  printf '%s\n' idle >"$FAKE/states"
  run watch 2>/dev/null || true
  muted "watch start clears a stale mute" 0
) &

(
  setup 0
  printf '%s\n' idle "sleep 3" >"$FAKE/states"
  { node 9 Stream/Input/Audio Claude; echo "sleep 1"; gone 9; } >"$FAKE/graph"
  run watch 2>/dev/null || true
  mutes "Claude recording mutes, then unmutes" "mute 1,mute 0"
) &

(
  setup 0
  printf '%s\n' idle "sleep 2" >"$FAKE/states"
  { node 9 Stream/Output/Audio Claude; node 10 Stream/Input/Audio "Chromium input"; } >"$FAKE/graph"
  run watch 2>/dev/null || true
  mutes "Claude playing or another app recording doesn't mute" ""
) &

(
  setup 0
  printf '%s\n' idle "sleep 3" >"$FAKE/states"
  { node 9 Stream/Input/Audio Claude; echo "sleep 0.7"; gone 9; echo "sleep 0.1"; node 11 Stream/Input/Audio Claude; echo "sleep 0.8"; gone 11; } >"$FAKE/graph"
  run watch 2>/dev/null || true
  mutes "Claude reopening the mic within the hold stays muted" "mute 1,mute 0"
) &

(
  setup 0
  printf '%s\n' "sleep 0.6" recording idle "sleep 2.5" >"$FAKE/states"
  { node 9 Stream/Input/Audio Claude; echo "sleep 2"; gone 9; } >"$FAKE/graph"
  run watch 2>/dev/null || true
  mutes "voxtype ending while Claude records stays muted" "mute 1,mute 0"
) &

(
  setup 0
  printf '%s\n' idle "sleep 3" >"$FAKE/states"
  { node 9 Stream/Input/Audio Claude; echo "sleep 2"; node 9 Stream/Input/Audio Claude; } >"$FAKE/graph"
  run watch 1 2>/dev/null || true
  mutes "Claude keeping the mic open unmutes after the limit" "mute 1,mute 0"
) &

(
  setup 0
  printf '%s\n' idle "sleep 4" >"$FAKE/states"
  node 9 Stream/Input/Audio Claude >"$FAKE/graph"
  touch "$FAKE/graph-ends"
  if run watch 2>/dev/null; then check "watch fails when PipeWire goes away" ok fail; fi
  muted "PipeWire's monitor ending unmutes" 0
) &

# A scenario that dies early fails the run too.
for job in $(jobs -p); do wait "$job" || touch "$work/failed"; done
if [ -e "$work/failed" ]; then exit 1; fi
echo "voxtype-call-mute: all checks passed"
