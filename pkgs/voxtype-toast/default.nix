{
  dms,
  jq,
  voxtype,
  writeShellApplication,
}:
writeShellApplication {
  name = "voxtype-toast";
  runtimeInputs = [
    dms
    jq
    voxtype
  ];
  text = ''
    # DMS info and warn toasts expire on their own; an error toast with a category is updated in place and its 5s timer restarted, so refreshing it every 3s keeps it up.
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
          while :; do
            dms ipc call toast errorWith "Recording" "" "" voxtype >/dev/null || true
            sleep 3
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
