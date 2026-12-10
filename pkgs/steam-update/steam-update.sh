# Starts Steam windowless so it installs any client update, and with STEAM_UPDATE_GAME_TIMEOUT set
# any queued game updates, then quits it unless a Steam window has opened since.

logs=${XDG_DATA_HOME:-$HOME/.local/share}/Steam/logs
log=$logs/console_log.txt
content=$logs/content_log.txt
unit=steam-update-client
timeout=${STEAM_UPDATE_TIMEOUT:-600}
game_timeout=${STEAM_UPDATE_GAME_TIMEOUT:-0}

if pgrep -u "$(id -u)" -x steam >/dev/null; then
  echo "Steam is already running; nothing to do"
  exit 0
fi

# Steam is closed, so its launch options can be written; game-env-apply comes with the gaming role.
if command -v game-env-apply >/dev/null; then
  game-env-apply || echo "game-env-apply failed; starting Steam anyway"
fi

offset=$(stat -c %s "$log" 2>/dev/null || echo 0)
content_offset=$(stat -c %s "$content" 2>/dev/null || echo 0)

# Its own unit, so a Steam you take over keeps running after this service exits.
systemd-run --user --unit="$unit" --collect --quiet -- steam -silent

# The client logs this once per start, after the updater has finished.
started() {
  local size
  size=$(stat -c %s "$log" 2>/dev/null || echo 0)
  if ((size < offset)); then offset=0; fi
  tail -c +"$((offset + 1))" "$log" 2>/dev/null | grep -q "System startup time"
}

for ((i = 0; i < timeout; i += 5)); do
  started && break
  systemctl --user is-active --quiet "$unit" || {
    echo "Steam exited before it finished starting"
    exit 0
  }
  sleep 5
done
started || echo "Steam didn't finish starting in ${timeout}s"
window_open() {
  niri msg -j windows | jq -e 'any(.[]; .app_id == "steam" or ((.app_id // "") | startswith("steam_app_")))' >/dev/null
}

# True while any app's latest state this session includes Update Running; a suspended or finished one drops it.
updating() {
  local size
  size=$(stat -c %s "$content" 2>/dev/null || echo 0)
  if ((size < content_offset)); then content_offset=0; fi
  tail -c +"$((content_offset + 1))" "$content" 2>/dev/null |
    awk '/AppID [0-9]+ state changed :/ { state[$4] = $0 } END { for (a in state) if (state[a] ~ /Update Running/) exit 0; exit 1 }'
}

# The client checks for further updates and logs in shortly after it starts.
sleep 30

# The scheduler hands one app to the next within seconds, so a minute with none running means the queue is done.
if ((game_timeout > 0)); then
  idle=0
  for ((waited = 0; ; waited += 30)); do
    if window_open; then
      echo "A Steam window is open; leaving Steam running"
      exit 0
    fi
    systemctl --user is-active --quiet "$unit" || {
      echo "Steam was closed while updating games"
      exit 0
    }
    if updating; then
      idle=0
    else
      idle=$((idle + 30))
      ((idle < 60)) || break
    fi
    if ((waited >= game_timeout)); then
      echo "Games still updating after ${game_timeout}s; quitting Steam anyway"
      break
    fi
    sleep 30
  done
fi

if window_open; then
  echo "A Steam window is open; leaving Steam running"
  exit 0
fi

steam -shutdown >/dev/null 2>&1 || true
for ((i = 0; i < 60; i++)); do
  systemctl --user is-active --quiet "$unit" || exit 0
  sleep 1
done
systemctl --user stop "$unit"
