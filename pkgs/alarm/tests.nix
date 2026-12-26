{
  callPackage,
  jq,
  libfaketime,
  runCommandLocal,
  writeShellScriptBin,
  symlinkJoin,
}:
let
  # Timers are logged, not started; a ring's notification runs $WHILE_RINGING, answers Dismiss and is logged.
  fakeSystemd = symlinkJoin {
    name = "fake-systemd";
    paths = [
      (writeShellScriptBin "systemctl" "true")
      (writeShellScriptBin "systemd-run" ''echo "systemd-run $*" >>"$LOG"'')
    ];
  };
  fakeNotify = writeShellScriptBin "notify-send" ''
    echo "notify $*" >>"$LOG"
    if [ "$1" = -p ]; then
      echo 1
      [ -z "''${WHILE_RINGING:-}" ] || $WHILE_RINGING >/dev/null
      echo dismiss
    fi
  '';
  fakePipewire = writeShellScriptBin "pw-play" "sleep 0.1";
  fakeGlib = writeShellScriptBin "gdbus" "true";
  # The store path is baked into the script, so it names the Linux sandbox's build dir.
  alarm = callPackage ./. {
    store = "/build/store";
    systemd = fakeSystemd;
    libnotify = fakeNotify;
    pipewire = fakePipewire;
    glib = fakeGlib;
  };
in
runCommandLocal "alarm-tests"
  {
    nativeBuildInputs = [
      alarm
      jq
      libfaketime
    ];
  }
  ''
    export HOME=$PWD/home LOG=$PWD/log TZ=UTC
    mkdir -p "$HOME" /build/store
    touch "$LOG"
    fail=0
    expect() {
      if [ "$1" != "$2" ]; then
        printf 'FAIL %s:\n  got      %s\n  expected %s\n' "$3" "$1" "$2"
        fail=1
      fi
    }
    on() { faketime "$1" "''${@:2}"; }
    epoch() { date -d "$1" +%s; }
    field() { sed -n "s/^$2=//p" "/build/store/$1"; }

    # 2026-11-25 is a Wednesday.
    id=$(on '2026-11-25 12:00:00' alarm weekdays 7:30 gym | cut -f1)
    tag=r$(cksum <<<"Mon,Tue,Wed,Thu,Fri 07:30" | cut -d' ' -f1)

    on '2026-11-25 12:00:00' alarm skip "$id" >/dev/null
    expect "$(field "$id" handled)" "$(epoch '2026-11-26 07:30')" "skip marks the next occurrence handled"
    on '2026-11-25 12:00:00' alarm skip "$id" >/dev/null
    expect "$(field "$id" handled)" "$(epoch '2026-11-26 07:30')" "skipping again skips the same occurrence"

    expect "$(on '2026-11-25 12:00:00' alarm ls --json | jq '.[0].at')" "$(epoch '2026-11-27 07:30')" \
      "ls --json shows the occurrence after the skipped one"
    expect "$(on '2026-11-25 12:00:00' alarm ls | cut -f2)" "Fri 07:30 (in 43h30m) ⟳ weekdays 07:30" \
      "ls shows the occurrence after the skipped one"

    : >"$LOG"
    on '2026-11-26 07:30:03' alarm ring "$id" "$tag"
    expect "$(grep -c notify "$LOG")" 0 "the skipped occurrence doesn't ring"
    on '2026-11-27 07:30:03' alarm ring "$id" "$tag"
    expect "$(grep -c 'notify -p' "$LOG")" 1 "the occurrence after it rings"
    expect "$(field "$id" handled)" "$(epoch '2026-11-27 07:30')" "and is handled once dismissed"

    # A skip landing while the previous occurrence rings, as from another host.
    late=$(on '2026-11-30 12:00:00' alarm weekdays 8:00 late | cut -f1)
    WHILE_RINGING="alarm skip $late" on '2026-12-01 08:00:01' alarm ring "$late" "r$(cksum <<<"Mon,Tue,Wed,Thu,Fri 08:00" | cut -d' ' -f1)"
    expect "$(field "$late" handled)" "$(epoch '2026-12-02 08:00')" "a ring ending after a skip doesn't undo it"

    snoozed=$(on '2026-11-25 12:00:00' alarm daily 9:00 tea | cut -f1)
    printf 'at=%s\n' "$(epoch '2026-11-25 12:05')" >>"/build/store/$snoozed"
    on '2026-11-25 12:00:00' alarm skip "$snoozed" >/dev/null
    expect "$(field "$snoozed" at)" "$(epoch '2026-11-25 12:05')" "a pending snoozed ring is left alone"
    expect "$(field "$snoozed" handled)" "$(epoch '2026-11-26 09:00')" "while the next occurrence is skipped"

    once=$(on '2026-11-25 12:00:00' alarm 10m tea | cut -f1)
    if msg=$(on '2026-11-25 12:00:00' alarm skip "$once" 2>&1); then
      echo "FAIL skip on a one-shot fails"; fail=1
    fi
    expect "$msg" "alarm: tea rings once; cancel it with alarm rm $once" "and points to alarm rm"
    if on '2026-11-25 12:00:00' alarm skip deadbeef 2>/dev/null; then
      echo "FAIL skip on an unknown id fails"; fail=1
    fi

    at=$(epoch '2026-11-25 15:00')
    expect "$(on '2026-11-25 12:00:00' alarm add --id 0000beef --source job "@$at" class | cut -f1)" 0000beef "--id sets the given id"
    expect "$(field 0000beef at) $(field 0000beef source)" "$at job" "@EPOCH rings then, and source= marks the job"
    on '2026-11-25 12:00:00' alarm add --id 0000beef --source job "@$at" renamed >/dev/null
    expect "$(field 0000beef label)" renamed "the same source replaces its own alarm"
    if on '2026-11-25 12:00:00' alarm add --id 0000beef --source other "@$at" x 2>/dev/null; then
      echo "FAIL another source can't replace it"; fail=1
    fi
    if on '2026-11-25 12:00:00' alarm add --id 0000cafe "@$at" x 2>/dev/null; then
      echo "FAIL --id needs --source"; fail=1
    fi
    if on '2026-11-25 12:00:00' alarm add "@$(epoch '2026-11-25 11:00')" x 2>/dev/null; then
      echo "FAIL a past @EPOCH is refused"; fail=1
    fi
    on '2026-11-25 14:59:00' alarm snooze 0000beef >/dev/null
    expect "$(field 0000beef source)" job "a snooze keeps source="

    on '2026-11-25 12:00:00' alarm add --id 0000beef --source job "@$at" class >/dev/null
    on '2026-11-25 12:00:00' alarm rm 0000beef
    expect "$(cat /build/store/0000beef)" "$(printf 'at=%s\nlabel=class\nsource=job\ncancelled=1' "$at")" "rm marks a job's one-shot cancelled"
    expect "$(on '2026-11-25 12:00:00' alarm ls --json | jq 'map(select(.id == "0000beef")) | length')" 0 "ls leaves it out"
    : >"$LOG"
    on '2026-11-25 12:00:00' alarm sync
    on '2026-11-25 15:00:00' alarm ring 0000beef "$at"
    expect "$(grep -c -e 0000beef -e notify "$LOG")" 0 "it gets no timer and doesn't ring"
    if on '2026-11-25 12:00:00' alarm snooze 0000beef 2>/dev/null || on '2026-11-25 12:00:00' alarm rm 0000beef 2>/dev/null; then
      echo "FAIL a cancelled alarm can't be snoozed or cancelled again"; fail=1
    fi
    marker=$(cat /build/store/0000beef)
    on '2026-11-25 12:00:00' alarm add --id 0000beef --source job "@$at" renamed 2>/dev/null ||
      { echo "FAIL adding a cancelled ID succeeds"; fail=1; }
    on '2026-11-25 12:00:00' alarm rm --source job 0000beef || { echo "FAIL a job's rm of a cancelled ID succeeds"; fail=1; }
    expect "$(cat /build/store/0000beef)" "$marker" "a job's add and rm leave the marker alone"
    on '2026-11-25 15:00:00' alarm add --id 0000beef --source job "@$((at + 60))" again >/dev/null
    expect "$(field 0000beef label)$(field 0000beef cancelled)" again "once its time has passed, the ID can be set again"
    if on '2026-11-25 12:00:00' alarm rm --source other 0000beef 2>/dev/null; then
      echo "FAIL a job can't remove another source's alarm"; fail=1
    fi
    on '2026-11-25 12:00:00' alarm rm --source job 0000beef
    expect "$(ls /build/store/0000beef 2>/dev/null)" "" "a job's own removal deletes the file"

    on '2026-11-25 12:00:00' alarm add --id 0000beef --source job "@$at" class >/dev/null
    on '2026-11-25 12:00:00' alarm snooze 0000beef
    on '2026-11-25 12:01:00' alarm snooze 0000beef
    on '2026-11-25 12:01:00' alarm add --id 0000beef --source job "@$(field 0000beef at)" renamed >/dev/null
    on '2026-11-25 12:02:00' alarm rm 0000beef
    expect "$(cat /build/store/0000beef)" "$(printf 'at=%s\nlabel=renamed\nsource=job\ncancelled=1' "$at")" \
      "cancelling a job's alarm snoozed early holds until the time it was set for"
    rm /build/store/0000beef

    on '2026-11-25 12:00:00' alarm add --id 0000beef --source job "@$at" class >/dev/null
    on '2026-11-25 12:00:00' alarm add --id 0000cafe --source job weekdays 9:00 series >/dev/null
    on '2026-11-25 12:00:00' alarm rm "$once"
    expect "$(ls "/build/store/$once" 2>/dev/null)" "" "rm deletes a hand-set alarm"
    on '2026-11-25 12:00:00' alarm rm --all
    expect "$(ls /build/store)" 0000beef "rm --all deletes the rest, a job's repeating alarm included, and marks the job's one-shot"
    on '2026-11-25 12:00:00' alarm rm --all
    expect "$(ls /build/store)" 0000beef "a second rm --all leaves the marker"
    on '2026-11-25 14:59:59' alarm sync
    expect "$(ls /build/store)" 0000beef "the marker stays until the alarm's time"
    on '2026-11-25 15:00:00' alarm sync
    expect "$(ls /build/store)" "" "a sync after it removes the marker"

    if [ "$fail" != 0 ]; then exit 1; fi
    touch $out
  ''
