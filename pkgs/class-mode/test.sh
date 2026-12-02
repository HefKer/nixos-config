# Usage: bash test.sh CLASS_MODE_SCRIPT; runs on/off cycles against stub dms and wpctl that keep their state in files.
set -euo pipefail
script=$1
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin"
export XDG_STATE_HOME=$work/state FAKE=$work/fake PATH=$work/bin:$PATH

cat >"$work/bin/dms" <<'EOF'
#!/usr/bin/env bash
[ "$3" = toast ] && { echo "$5" >>"$FAKE/toasts"; exit 0; }
case $4 in
  getDoNotDisturb) cat "$FAKE/dnd" ;;
  getDoNotDisturbUntil) cat "$FAKE/until" ;;
  enableDoNotDisturbIndefinitely) echo true >"$FAKE/dnd"; echo 0 >"$FAKE/until" ;;
  enableDoNotDisturbUntil) echo true >"$FAKE/dnd"; echo "$5" >"$FAKE/until" ;;
  disableDoNotDisturb) echo false >"$FAKE/dnd"; echo 0 >"$FAKE/until" ;;
  *) exit 1 ;;
esac
EOF
cat >"$work/bin/wpctl" <<'EOF'
#!/usr/bin/env bash
case $1 in
  get-volume) if [ "$(cat "$FAKE/muted")" = 1 ]; then echo "Volume: 0.50 [MUTED]"; else echo "Volume: 0.50"; fi ;;
  set-mute) echo "$3" >"$FAKE/muted" ;;
esac
EOF
chmod +x "$work/bin/"*
# The build sandbox has no /usr/bin/env.
sed -i "1s|.*|#!$BASH|" "$work/bin/"*

fails=0
setup() {
  rm -rf "$FAKE" "$XDG_STATE_HOME"
  mkdir -p "$FAKE"
  echo "$1" >"$FAKE/dnd"
  echo "$2" >"$FAKE/until"
  echo "$3" >"$FAKE/muted"
}
expect() {
  local got="$(cat "$FAKE/dnd") $(cat "$FAKE/until") $(cat "$FAKE/muted")"
  if [ "$got" != "$2" ]; then
    echo "FAIL $1: got '$got', want '$2'"
    fails=$((fails + 1))
  fi
}
run() { bash -euo pipefail "$script" "$@"; }
future=$(($(date +%s%3N) + 3600000))

setup false 0 0
run on
expect "on sets DND and mute" "true 0 1"
run on
run off
expect "off restores both" "false 0 0"
run off
expect "off twice is a no-op" "false 0 0"

setup true 0 1
run on
run off
expect "prior DND and mute survive" "true 0 1"

setup true "$future" 0
run on
expect "timed DND becomes indefinite" "true 0 1"
run off
expect "timed DND comes back" "true $future 0"

setup true 1000 0
run on
run off
expect "timed DND expired meanwhile ends" "false 0 0"

setup false 0 0
run on
echo false >"$FAKE/dnd"
echo 0 >"$FAKE/muted"
run off
expect "a change made on campus stays" "false 0 0"

setup true "$future" 0
run on
echo false >"$FAKE/dnd"
run off
expect "DND turned off on campus stays off" "false 0 0"

setup false 0 0
run on
run off
echo 1 >"$FAKE/muted"
run on
run off
expect "a mute between cycles counts as prior" "false 0 1"

setup false 0 0
run on
echo true >"$FAKE/dnd"
echo 1 >"$FAKE/muted"
run off
expect "a mute on campus with DND left is undone with it" "false 0 0"

setup false 0 0
mkdir -p "$XDG_STATE_HOME/class-mode"
echo "false 0 false" >"$XDG_STATE_HOME/class-mode/pending"
echo true >"$FAKE/dnd"
run on
run off
expect "a retry after a partial on keeps the first record" "false 0 0"

setup false 0 0
echo garbage >"$FAKE/dnd"
if run on 2>/dev/null; then
  echo "FAIL on with DMS not answering should fail"
  fails=$((fails + 1))
fi
if [ -e "$XDG_STATE_HOME/class-mode/pending" ]; then
  echo "FAIL a failed read must record nothing"
  fails=$((fails + 1))
fi

setup false 0 0
run on
run off
toasts=$(paste -sd, "$FAKE/toasts")
if [ "$toasts" != "Class mode on,Class mode off" ]; then
  echo "FAIL toasts: $toasts"
  fails=$((fails + 1))
fi

cat >"$work/bin/nmcli" <<'EOF'
#!/usr/bin/env bash
if [ "$1" = monitor ]; then
  # Each event waits until the watcher has looked, so a fast stub can't skip a state.
  while read -r active; do
    echo "$active" >"$FAKE/active"
    rm -f "$FAKE/looked"
    echo "event"
    until [ -e "$FAKE/looked" ]; do sleep 0.01; done
  done <"$FAKE/events"
else
  echo "lo:activated"; cat "$FAKE/active"; touch "$FAKE/looked"
fi
EOF
chmod +x "$work/bin/nmcli"
sed -i "1s|.*|#!$BASH|" "$work/bin/nmcli"
setup false 0 0
echo "HCCprivate:activated" >"$FAKE/active"
printf '%s\n' "HCCprivate:activated" "HCCprivate:deactivating" "Home:activated" "HCCprivate:activating" "HCCprivate:activated" >"$FAKE/events"
if run watch HCCprivate; then
  echo "FAIL watch should exit 1 when nmcli monitor ends"
  fails=$((fails + 1))
fi
toasts=$(paste -sd, "$FAKE/toasts")
if [ "$toasts" != "Class mode on,Class mode off,Class mode on" ]; then
  echo "FAIL watch toasts (connected at start, left, came back): $toasts"
  fails=$((fails + 1))
fi
expect "watch ends in class mode" "true 0 1"

[ "$fails" = 0 ] && echo "class-mode: all tests pass"
exit "$fails"
