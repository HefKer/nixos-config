# Quits an open app and starts the build the system ships now. `restart-app` picks in fuzzel, outdated ones first and marked ●; `restart-app ID` takes a desktop entry's name, and `restart-app audio` restarts PipeWire.

usage="Usage: restart-app [audio | DESKTOP-ID]
Quits an open app and starts it again; with no argument, picks one in fuzzel."

case ${1:-} in
-h | --help)
  echo "$usage"
  exit 0
  ;;
esac

proc=${PROC:-/proc}
IFS=: read -ra dirs <<<"${XDG_DATA_HOME:-$HOME/.local/share}:${XDG_DATA_DIRS:-/usr/share}"

# The desktop file of app-id $1: the one named after it, else the one claiming it as its window class.
entry() {
  local d f
  for d in "${dirs[@]}"; do
    f=$d/applications/$1.desktop
    if [ -f "$f" ]; then
      echo "$f"
      return
    fi
  done
  for d in "${dirs[@]}"; do
    f=$(grep -lixF "StartupWMClass=$1" "$d"/applications/*.desktop 2>/dev/null | head -n1) || true
    if [ -n "$f" ]; then
      echo "$f"
      return
    fi
  done
}

field() { sed -n "s/^$2=//p" "$1" | head -n1; }

restart_audio() {
  systemctl --user restart pipewire.service pipewire-pulse.service wireplumber.service
  # Chromium and Electron keep all sound in one helper process that never reconnects; killed, it comes back with the next sound.
  local p
  for p in "$proc"/[0-9]*; do
    [ -O "$p" ] || continue
    if tr '\0' '\n' 2>/dev/null <"$p/cmdline" | grep -qxF -e '--utility-sub-type=audio.mojom.AudioService'; then
      kill "${p##*/}" 2>/dev/null || true
    fi
  done
  notify-send -a restart-app "Audio restarted" "Press play again; rejoin a call if you were in one."
}

# "id<TAB>pids<TAB>name<TAB>icon<TAB>stale" for each open app with a desktop entry. Terminals are left out: quitting one kills what runs in it.
apps() {
  local stale app pids f id mark p
  stale=" $(stale-apps --pids | tr '\n' ' ') "
  while IFS=$'\t' read -r app pids; do
    f=$(entry "$app")
    [ -n "$f" ] || continue
    if field "$f" Categories | grep -q TerminalEmulator; then continue; fi
    id=$(basename "$f" .desktop)
    mark=
    for p in $pids; do
      if [[ $stale == *" $p "* ]]; then mark=stale; fi
    done
    printf '%s\t%s\t%s\t%s\t%s\n' "$id" "$pids" "$(field "$f" Name)" "$(field "$f" Icon)" "$mark"
  done < <(niri msg --json windows |
    jq -r '[.[] | select(.app_id and .pid)] | group_by(.app_id)[] | [.[0].app_id, (map(.pid) | unique | join(" "))] | @tsv')
}

pick=${1:-}
open=
if [ "$pick" != audio ]; then
  open=$(apps | sort -t$'\t' -k5,5r -k3,3f)
fi

if [ -z "$pick" ]; then
  audio="   Audio (PipeWire)"
  pending=$(audio-pending)
  if [ -n "$pending" ]; then audio="● Audio (PipeWire): new $pending"; fi
  mapfile -t ids < <(
    [ -z "$open" ] || cut -f1 <<<"$open"
    echo audio
  )
  i=$({
    [ -z "$open" ] || awk -F'\t' '{ printf "%s%s%c%s%c%s\n", ($5 ? "● " : "   "), $3, 0, "icon", 31, $4 }' <<<"$open"
    printf '%s\0icon\x1faudio-card\n' "$audio"
  } | fuzzel --dmenu --index --prompt "restart: ") || exit 0
  # Text typed without a match comes back as -1.
  if ! [[ $i =~ ^[0-9]+$ ]] || ((i >= ${#ids[@]})); then exit 0; fi
  pick=${ids[$i]}
fi

if [ "$pick" = audio ]; then
  restart_audio
else
  row=$(awk -F'\t' -v id="$pick" '$1 == id' <<<"$open")
  if [ -z "$row" ]; then
    notify-send -a restart-app "$pick isn't open"
    exit 1
  fi
  IFS=$'\t' read -r _ pids name _ <<<"$row"
  for p in $pids; do kill "$p" 2>/dev/null || true; done
  # An app still running would take the new start as "show your window", so wait until it is gone; never forced, as it may be asking to save.
  tries=${TRIES:-75}
  for p in $pids; do
    while [ -e "$proc/$p" ]; do
      if ((tries-- <= 0)); then
        notify-send -a restart-app "$name didn't quit" "Close it yourself, then open it again."
        exit 1
      fi
      sleep 0.2
    done
  done
  niri msg action spawn -- gtk-launch "$pick"
fi
repeat record restart-app "$pick"
