# Usage: mic-voice toggle | pick | set VOICE | normal | current | list | audition on|off
# The prelude (default.nix) sets node, output, voices (normal first) and controls, the mixer gain each voice's slot answers to.
run=${XDG_RUNTIME_DIR:?}/mic-voice
# In the runtime dir, so the active voice ends with the session; the last pick is kept across sessions.
active=$run/active
auditioning=$run/audition
last=${XDG_STATE_HOME:-$HOME/.local/state}/mic-voice/last

usage() {
  sed -n 's/^# Usage: //p' "$0" >&2
  exit 1
}

slot() {
  local i
  for i in "${!voices[@]}"; do
    if [ "${voices[$i]}" = "$1" ]; then
      echo "$i"
      return 0
    fi
  done
  return 1
}

current() {
  local v
  v=$(cat "$active" 2>/dev/null) || v=normal
  if slot "$v" >/dev/null; then echo "$v"; else echo normal; fi
}

last_picked() {
  local v
  v=$(cat "$last" 2>/dev/null) || v=""
  if [ -n "$v" ] && [ "$v" != normal ] && slot "$v" >/dev/null; then echo "$v"; else echo "${voices[1]}"; fi
}

node_id() {
  local dump
  dump=$(pw-dump 2>/dev/null) || return 1
  jq -r --arg n "$node" 'first(.[] | select(.type == "PipeWire:Interface:Node" and .info.props."node.name" == $n) | .id) // empty' <<<"$dump"
}

# One set-param with every gain, exactly one of them 1: nothing relinks, so a recording stream keeps going.
set_voice() {
  local want=$1 k id params="" i
  k=$(slot "$want") || {
    echo "mic-voice: no voice $want; one of: ${voices[*]}" >&2
    exit 1
  }
  id=$(node_id) || id=""
  if [ -z "$id" ]; then
    echo "mic-voice: no $node node; is PipeWire running?" >&2
    [ "$want" = normal ] || exit 1
  else
    for i in "${!controls[@]}"; do
      params+=" \"${controls[$i]}\" $([ "$i" = "$k" ] && echo 1.0 || echo 0.0)"
    done
    pw-cli set-param "$id" Props "{ params = [$params ] }" >/dev/null
  fi
  mkdir -p "$run"
  echo "$want" >"$active"
  if [ "$want" = normal ]; then
    audition off
  else
    mkdir -p "${last%/*}"
    echo "$want" >"$last"
  fi
}

# Ports of direction $1 (-i or -o) whose name starts with $2.
ports() { pw-link "$1" | awk -v p="$2" 'index($0, p) == 1'; }
first_port() { ports "$@" | awk 'NR == 1'; }

# Links the voice chain's output into the default output as well, so you hear what the call hears.
audition() {
  local sink port src
  case $1 in
    on)
      [ -e "$auditioning" ] && return 0
      sink=$(pw-metadata 0 default.audio.sink | sed -n 's/.*"name":"\([^"]*\)".*/\1/p')
      [ -n "$sink" ] || {
        echo "mic-voice: no default output" >&2
        return 1
      }
      src=$(first_port -o "$output:")
      [ -n "$src" ] || {
        echo "mic-voice: no $output stream to hear" >&2
        return 1
      }
      mkdir -p "$run"
      echo "$sink" >"$auditioning"
      while read -r port; do
        pw-link "$src" "$port" 2>/dev/null || true
      done < <(ports -i "$sink:playback_")
      ;;
    off)
      sink=$(cat "$auditioning" 2>/dev/null) || return 0
      src=$(first_port -o "$output:")
      while read -r port; do
        pw-link -d "$src" "$port" 2>/dev/null || true
      done < <(ports -i "$sink:playback_")
      rm -f "$auditioning"
      ;;
    *) usage ;;
  esac
}

toggle() {
  if [ "$(current)" = normal ]; then set_voice "$(last_picked)"; else set_voice normal; fi
  repeat record mic-voice toggle
}

# Enter on a voice turns it on; the audition row flips hearing it yourself, and while that is on the menu stays open to try another. Closing it stops the audition.
pick() {
  local on rows i v n=$((${#voices[@]} - 1))
  trap 'audition off' EXIT
  while :; do
    on=$(current)
    rows=()
    for v in "${voices[@]:1}"; do
      if [ "$v" = "$on" ]; then rows+=("$v (on)"); else rows+=("$v"); fi
    done
    rows+=("normal")
    if [ -e "$auditioning" ]; then rows+=("stop hearing it"); else rows+=("hear it yourself"); fi
    i=$(printf '%s\n' "${rows[@]}" | fuzzel --dmenu --index --prompt "mic voice> " --lines ${#rows[@]}) || return 0
    if [ "$i" -eq $((n + 1)) ]; then
      if [ -e "$auditioning" ]; then audition off; else audition on; fi
      continue
    fi
    if [ "$i" -eq "$n" ]; then
      set_voice normal
      repeat record mic-voice normal
      return 0
    fi
    set_voice "${voices[i + 1]}"
    repeat record mic-voice set "${voices[i + 1]}"
    [ -e "$auditioning" ] || return 0
  done
}

case "${1:-}" in
  toggle) toggle ;;
  pick) pick ;;
  set)
    [ $# -eq 2 ] || usage
    set_voice "$2"
    ;;
  normal) set_voice normal ;;
  current) current ;;
  list) printf '%s\n' "${voices[@]}" ;;
  audition) audition "${2:-}" ;;
  *) usage ;;
esac
