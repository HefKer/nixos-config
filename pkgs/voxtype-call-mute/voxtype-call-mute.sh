# Usage: voxtype-call-mute watch [LIMIT_SECS] | mute | restore
# Mutes NODE (the mic's way into the soundboard mic) while voxtype records or transcribes, and unmutes it only if this script muted it.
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

# Driven by voxtype's state rather than its hooks: post_output_command skips some endings (a model that fails to load) and no hook runs when the daemon stops or crashes, while status --follow reports every return to idle and prints stopped once the daemon is gone.
watch() {
  local limit=${1:-180} phase=idle since=0 state last="" status
  restore
  exec 3< <(voxtype status --follow)
  while :; do
    if read -r -t 1 -u 3 state; then
      last=$state
      case $state in
        recording | streaming | transcribing)
          if [ "$phase" = idle ]; then
            mute
            phase=muted
            since=$SECONDS
          fi
          ;;
        *)
          restore
          phase=idle
          ;;
      esac
    else
      status=$?
      if ((status <= 128)); then break; fi
      # A daemon hung mid-dictation would otherwise keep the call from hearing the user.
      if [ "$phase" = muted ] && ((SECONDS - since >= limit)); then
        echo "voxtype-call-mute: still $last after ${limit}s, unmuting" >&2
        restore
        phase=expired
      fi
    fi
  done
  restore
  # status --follow ends only if voxtype goes away; failing lets systemd restart the watch.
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
