{
  dms,
  jq,
  voxtype,
  wireplumber,
  writeShellApplication,
}:
writeShellApplication {
  name = "voxtype-toast";
  runtimeInputs = [
    dms
    jq
    voxtype
    wireplumber
  ];
  text = ''
    # DMS info and warn toasts expire on their own; an error toast with a category is updated in place and its 5s timer restarted, so refreshing it keeps it up.
    refresher=""
    stop_refresher() {
      if [ -n "$refresher" ]; then
        kill "$refresher" 2>/dev/null || true
        wait "$refresher" 2>/dev/null || true
        refresher=""
      fi
    }
    trap 'stop_refresher; dms ipc call toast dismiss voxtype >/dev/null || true' EXIT

    while read -r state; do
      if [ "$state" = recording ]; then
        if [ -z "$refresher" ]; then
          # Polled each second, so a mute made mid-take shows within a second; voxtype records a muted source as silence.
          while :; do
            message="Recording"
            if [[ $(wpctl get-volume @DEFAULT_AUDIO_SOURCE@ 2>/dev/null) == *MUTED* ]]; then
              message="Recording: MIC MUTED (Caps+c)"
            fi
            dms ipc call toast errorWith "$message" "" "" voxtype >/dev/null || true
            sleep 1
          done &
          refresher=$!
        fi
      else
        stop_refresher
        dms ipc call toast dismiss voxtype >/dev/null || true
      fi
    done < <(voxtype status --follow --format json | jq --unbuffered -r .alt)
    # status --follow ends only if voxtype goes away; failing lets systemd restart the watch.
    exit 1
  '';
}
