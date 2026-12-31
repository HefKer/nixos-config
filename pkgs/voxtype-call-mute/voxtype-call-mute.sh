# Usage: voxtype-call-mute watch [LIMIT_SECS] | mute | restore
# Mutes NODE (the mic's way into the soundboard mic) while voxtype records or transcribes or the Claude app records, and unmutes it only if this script muted it.
node=${VOXTYPE_CALL_MUTE_NODE:-soundboard-pass.out}
# In the runtime dir: the node doesn't save its mute (state.restore-props false, audio.nix), so no mute outlives the session.
marker=${XDG_RUNTIME_DIR:?}/voxtype-call-mute/muted

# Prints the node's id, or nothing when it doesn't exist; fails when PipeWire isn't answering.
node_id() {
  local dump
  # Command substitution drops errexit, so the failure is returned by hand.
  dump=$(pw-dump) || return 1
  jq -r --arg n "$node" 'first(.[] | select(.type == "PipeWire:Interface:Node" and .info.props."node.name" == $n) | .id) // empty' <<<"$dump"
}

mute() {
  local id volume
  id=$(node_id)
  if [ -z "$id" ]; then
    echo "voxtype-call-mute: no $node node to mute" >&2
    return 0
  fi
  if [ ! -e "$marker" ]; then
    volume=$(wpctl get-volume "$id")
    # Muted already by the user, so restore must leave it muted.
    if [[ $volume == *MUTED* ]]; then return 0; fi
    # Written before muting, so a crash in between leaves restore something to check, never a mute it doesn't know of.
    mkdir -p "${marker%/*}"
    touch "$marker"
  fi
  wpctl set-mute "$id" 1
}

restore() {
  local id volume
  if [ ! -e "$marker" ]; then return 0; fi
  id=$(node_id)
  if [ -n "$id" ]; then
    volume=$(wpctl get-volume "$id")
    if [[ $volume == *MUTED* ]]; then wpctl set-mute "$id" 0; fi
  fi
  rm -f "$marker"
}

# Prints "claude on" when the Claude app opens a capture stream and "claude off" once its last one is gone. Matched on the stream existing, ahead of any sound flowing through it.
claude_streams() {
  pw-dump --monitor --no-colors | jq -n --unbuffered -r '
    foreach inputs as $dump ({ids: {}, was: false, now: false};
      .was = .now
      | reduce $dump[] as $o (.;
          if $o.info == null then del(.ids[$o.id | tostring])
          elif $o.type == "PipeWire:Interface:Node"
            and $o.info.props."media.class" == "Stream/Input/Audio"
            and $o.info.props."application.name" == "Claude"
          then .ids[$o.id | tostring] = true
          else . end)
      | .now = (.ids | length > 0);
      select(.was != .now) | if .now then "claude on" else "claude off" end)'
}

# Both recorders' events on one stream, "end NAME" when one stops reporting.
# voxtype is followed by state rather than its hooks: post_output_command skips some endings (a model that fails to load) and no hook runs when the daemon stops or crashes, while status --follow reports every return to idle and prints stopped once the daemon is gone.
events() {
  {
    voxtype status --follow | while read -r state; do
      case $state in
        recording | streaming | transcribing) echo "voxtype on" ;;
        *) echo "voxtype off" ;;
      esac
    done || true
    echo "end voxtype"
  } &
  {
    claude_streams || true
    echo "end pw-dump"
  } &
  wait
}

watch() {
  local limit=${1:-660} hold_us=500000 who what status now off_at="" muted=""
  # A recorder is in since while it records, until its limit or its end takes it out.
  local -A since=()
  restore
  exec 3< <(events)
  while :; do
    if read -r -t 0.2 -u 3 who what; then
      now=${EPOCHREALTIME/[.,]/}
      case "$who $what" in
        end\ *) break ;;
        # A hung recorder's further "on"s must not restart its limit, so since is set by the first and "expired" stays until "off".
        *\ on)
          since[$who]=${since[$who]:-$now}
          if [ "$who" = claude ]; then off_at=""; fi
          ;;
        # The filter chain still carries the last words when Claude lets go of the mic.
        claude\ off) off_at=$((now + hold_us)) ;;
        *\ off) unset "since[$who]" ;;
      esac
    else
      status=$?
      if ((status <= 128)); then break; fi
      now=${EPOCHREALTIME/[.,]/}
    fi
    if [ -n "$off_at" ] && ((now >= off_at)); then
      unset "since[claude]"
      off_at=""
    fi
    local want=""
    for who in "${!since[@]}"; do
      if [ "${since[$who]}" = expired ]; then continue; fi
      # Something hung mid-dictation would otherwise keep the call from hearing the user.
      if ((now - since[$who] >= limit * 1000000)); then
        echo "voxtype-call-mute: $who still recording after ${limit}s, unmuting" >&2
        since[$who]=expired
      else
        want=1
      fi
    done
    if [ "$want" != "$muted" ]; then
      if [ -n "$want" ]; then mute; else restore; fi
      muted=$want
    fi
  done
  restore
  # Either follower ends only if voxtype or PipeWire goes away; failing lets systemd restart the watch.
  exit 1
}

case ${1-} in
  watch) watch "${2-}" ;;
  mute) mute ;;
  restore) restore ;;
  *)
    echo "usage: voxtype-call-mute watch [LIMIT_SECS] | mute | restore" >&2
    exit 2
    ;;
esac
