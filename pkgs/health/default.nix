{
  lib,
  writeShellApplication,
  coreutils,
  gnugrep,
  libnotify,
  util-linux,
  probes,
  # Probe names whose findings only a plain `health` run lists, never the greeting or a notification.
  quiet ? [ ],
}:
writeShellApplication {
  name = "health";
  runtimeInputs = [
    coreutils
    gnugrep
    libnotify
    util-linux
  ];
  text = ''
    export LC_ALL=C
    state=''${XDG_STATE_HOME:-$HOME/.local/state}/health
    findings=$state/findings
    notified=$state/notified

    usage() {
      echo "usage: health [--greeting | --notify]" >&2
      exit 2
    }
    [ $# -le 1 ] || usage
    mode=''${1-}

    loud() {
      ${
        if quiet == [ ] then
          "cat"
        else
          "grep -vE ${lib.escapeShellArg "^(${lib.concatMapStringsSep "|" lib.escapeRegex quiet}) "} || true"
      }
    }

    case $mode in
      "" | --notify) ;;
      --greeting)
        [ -e "$findings" ] || exit 0
        n=$(loud <"$findings" | wc -l)
        if [ "$n" != 0 ]; then
          if [ "$n" = 1 ]; then noun=finding; else noun=findings; fi
          echo "⚠ $n health $noun — run 'health'"
        fi
        exit 0
        ;;
      *) usage ;;
    esac

    # Prefixes each stdout line with the probe name; a probe that exits non-zero is a finding itself; fd 9 is closed so a daemon a probe spawns can't hold the lock.
    run() {
      local name=$1 out status=0 line
      out=$("$2" 9>&-) || status=$?
      while IFS= read -r line; do
        if [ -n "$line" ]; then printf '%s %s\n' "$name" "$line"; fi
      done <<<"$out"
      if [ "$status" != 0 ]; then printf '%s probe exited %s\n' "$name" "$status"; fi
    }

    mkdir -p "$state"
    exec 9>"$state/lock"
    flock 9
    next=$(mktemp "$state/.findings.XXXXXX")
    trap 'rm -f "$next"' EXIT

    {
    ${lib.concatStrings (
      lib.mapAttrsToList (name: exe: ''
        run ${lib.escapeShellArg name} ${lib.escapeShellArg exe}
      '') probes
    )}
    } | sort -u >"$next"

    # Compared against the last set a notification went out for, so a failed send retries and a manual run doesn't swallow one.
    if [ "$mode" = --notify ]; then
      [ -e "$notified" ] || : >"$notified"
      new=$(loud <"$next" | comm -13 "$notified" -)
      sent=1
      if [ -n "$new" ]; then
        n=$(wc -l <<<"$new")
        if [ "$n" = 1 ]; then noun=finding; else noun=findings; fi
        notify-send -a health "$n new health $noun" "$(head -n 5 <<<"$new")" || sent=0
      fi
      if [ "$sent" = 1 ]; then cp "$next" "$notified"; else echo "health: notify-send failed; retrying next run" >&2; fi
    fi

    mv "$next" "$findings"
    trap - EXIT

    if [ "$mode" = "" ]; then
      if [ -s "$findings" ]; then cat "$findings"; else echo "no health findings"; fi
    fi
  '';
}
