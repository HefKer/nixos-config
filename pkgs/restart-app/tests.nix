{
  callPackage,
  runCommandLocal,
  symlinkJoin,
  writeShellScriptBin,
}:
let
  log = name: writeShellScriptBin name ''echo "${name} $*" >>"$LOG"'';
  restart-app = callPackage ./. {
    audio-pending = writeShellScriptBin "audio-pending" ''echo "''${PENDING:-}"'';
    # Keeps the menu it was given, then answers $ANSWER.
    fuzzel = writeShellScriptBin "fuzzel" ''tr '\0\037' '||' >"$MENU"; echo "$ANSWER"'';
    libnotify = log "notify-send";
    niri = writeShellScriptBin "niri" ''
      if [ "$2" = --json ]; then cat "$WINDOWS"; else shift; echo "''${*//\/nix\/store\/*\//}" >>"$LOG"; fi
    '';
    repeat = log "repeat";
    stale-apps = writeShellScriptBin "stale-apps" ''echo "''${STALE:-}"'';
    systemd = symlinkJoin {
      name = "fake-systemd";
      paths = [ (log "systemctl") ];
    };
  };
in
runCommandLocal "restart-app-tests" { nativeBuildInputs = [ restart-app ]; } ''
  export HOME=$PWD XDG_DATA_HOME=$PWD/share XDG_DATA_DIRS=$PWD/none LOG=$PWD/log MENU=$PWD/menu WINDOWS=$PWD/windows ANSWER= TRIES=10
  mkdir -p share/applications
  desk() { printf '[Desktop Entry]\nName=%s\nIcon=%s\nStartupWMClass=%s\nCategories=%s\n' "$2" "$3" "$4" "$5" >"share/applications/$1.desktop"; }
  desk spotify Spotify spotify-client spotify "Audio;"
  desk slack Slack slack Slack "Network;"
  desk term Term term term "System;TerminalEmulator;"
  fail=0
  expect() {
    if [ "$1" != "$2" ]; then
      printf 'FAIL %s:\n  got      %s\n  expected %s\n' "$3" "$1" "$2"
      fail=1
    fi
  }
  open() {
    sleep 100 & a=$!
    sleep 100 & b=$!
    sleep 100 & t=$!
    disown -a
    echo "[{\"app_id\":\"Slack\",\"pid\":$a},{\"app_id\":\"spotify\",\"pid\":$b},{\"app_id\":\"spotify\",\"pid\":$b},{\"app_id\":\"term\",\"pid\":$t},{\"app_id\":\"nameless\",\"pid\":$t},{\"app_id\":null,\"pid\":null}]" >"$WINDOWS"
    : >"$LOG"
  }

  open
  STALE=$b ANSWER=-1 restart-app
  expect "$(cat "$MENU")" "● Spotify|icon|spotify-client
     Slack|icon|slack
     Audio (PipeWire)|icon|audio-card" "outdated first, terminals and unknown apps left out"
  expect "$(cat "$LOG")" "" "no match does nothing"
  kill -0 "$a" "$b" || expect dead alive "no match kills nothing"

  PENDING=settings ANSWER=-1 restart-app
  expect "$(tail -n1 "$MENU")" "● Audio (PipeWire): new settings|icon|audio-card" "PipeWire marked when pending"

  STALE=$b ANSWER=0 restart-app
  expect "$(cat "$LOG")" "action spawn -- gtk-launch spotify
  repeat record restart-app spotify" "restarts the pick"
  kill -0 "$b" 2>/dev/null && expect alive dead "the pick was quit"
  kill -0 "$a" || expect dead alive "other apps stay"

  : >"$LOG"
  restart-app slack
  expect "$(head -n1 "$LOG")" "action spawn -- gtk-launch slack" "restarts by id, matched by window class"

  : >"$LOG"
  echo '[]' >"$WINDOWS"
  restart-app slack && expect 0 1 "an app that isn't open fails"
  expect "$(cat "$LOG")" "notify-send -a restart-app slack isn't open" "and says so"

  bash -c 'trap "" TERM; while :; do sleep 0.1; done' & s=$!
  disown
  sleep 0.3
  echo "[{\"app_id\":\"spotify\",\"pid\":$s}]" >"$WINDOWS"
  : >"$LOG"
  restart-app spotify && expect 0 1 "an app that won't quit fails"
  expect "$(cat "$LOG")" "notify-send -a restart-app Spotify didn't quit Close it yourself, then open it again." "and is neither forced nor started twice"
  kill -9 "$s"

  sleep 100 & o=$!
  bash -c 'while :; do sleep 0.1; done' x --utility-sub-type=audio.mojom.AudioService & h=$!
  disown -a
  sleep 0.3
  : >"$LOG"
  restart-app audio
  sleep 0.3
  expect "$(head -n1 "$LOG")" "systemctl --user restart pipewire.service pipewire-pulse.service wireplumber.service" "restarts PipeWire"
  kill -0 "$h" 2>/dev/null && expect alive dead "the audio helper was killed"
  kill -0 "$o" || expect dead alive "the app itself stays"

  [ "$fail" = 0 ] && touch "$out"
''
