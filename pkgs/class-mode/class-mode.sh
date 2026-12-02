# Usage: class-mode on | off | watch CONNECTION_ID
# The state recorded before class mode lives in $XDG_STATE_HOME, not $XDG_RUNTIME_DIR, so leaving after a logout or reboot still restores it.
state_dir=${XDG_STATE_HOME:-$HOME/.local/state}/class-mode
pending=$state_dir/pending
prior=$state_dir/prior
sink=@DEFAULT_AUDIO_SINK@

dnd() { dms ipc call notifications "$@"; }
toast() { dms ipc call toast info "$1" >/dev/null || true; }

# Prints "DND UNTIL MUTED", or fails when DMS or PipeWire isn't answering yet.
current() {
  local on until volume
  on=$(dnd getDoNotDisturb)
  until=$(dnd getDoNotDisturbUntil)
  volume=$(wpctl get-volume "$sink")
  if [[ ($on != true && $on != false) || ! $until =~ ^[0-9]+$ || $volume != Volume:* ]]; then
    echo "class-mode: unexpected state: dnd=$on until=$until volume=$volume" >&2
    return 1
  fi
  if [[ $volume == *MUTED* ]]; then volume=true; else volume=false; fi
  echo "$on $until $volume"
}

class_on() {
  if [ -e "$prior" ]; then return 0; fi
  # pending survives a failure part-way, so a retry never records class mode's own DND and mute as the prior state.
  if [ ! -e "$pending" ]; then
    local state
    state=$(current)
    mkdir -p "$state_dir"
    echo "$state" >"$pending.tmp"
    mv "$pending.tmp" "$pending"
  fi
  dnd enableDoNotDisturbIndefinitely >/dev/null
  wpctl set-mute "$sink" 1
  mv "$pending" "$prior"
  toast "Class mode on"
}

class_off() {
  local file
  if [ -e "$prior" ]; then file=$prior; elif [ -e "$pending" ]; then file=$pending; else return 0; fi
  local was_on was_until was_muted state on until muted
  read -r was_on was_until was_muted <"$file"
  state=$(current)
  read -r on until muted <<<"$state"
  # Only what class mode set is undone: DND still indefinite and the sink still muted; a change made on campus stays.
  if [ "$on" = true ] && [ "$until" = 0 ]; then
    if [ "$was_on" = false ]; then
      dnd disableDoNotDisturb >/dev/null
    elif [ "$was_until" != 0 ]; then
      if ((was_until > $(date +%s%3N))); then
        dnd enableDoNotDisturbUntil "$was_until" >/dev/null
      else
        dnd disableDoNotDisturb >/dev/null
      fi
    fi
  fi
  if [ "$muted" = true ] && [ "$was_muted" = false ]; then
    wpctl set-mute "$sink" 0
  fi
  rm -f "$prior" "$pending"
  toast "Class mode off"
}

# Checking the active connections at start, before any event, is what applies class mode at login when already connected.
watch() {
  local id=$1 last="" want active
  apply() {
    # Captured first: grep -q quitting early would SIGPIPE nmcli and, under pipefail, read as disconnected.
    active=$(nmcli -t -g NAME,STATE connection show --active)
    if grep -qxF "$id:activated" <<<"$active"; then want=on; else want=off; fi
    if [ "$want" = "$last" ]; then return 0; fi
    "class_$want"
    last=$want
  }
  apply
  while read -r _; do apply; done < <(nmcli monitor)
  # nmcli monitor ends when NetworkManager goes away; failing lets systemd restart the watch.
  exit 1
}

case ${1-} in
  on) class_on ;;
  off) class_off ;;
  watch) watch "$2" ;;
  *)
    echo "usage: class-mode on | off | watch CONNECTION_ID" >&2
    exit 2
    ;;
esac
