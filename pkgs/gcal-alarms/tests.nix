{
  callPackage,
  jq,
  libfaketime,
  runCommandLocal,
  symlinkJoin,
  writeShellScriptBin,
  writeText,
}:
let
  # Units are files in $UNITS, one folder per pretend host; none ever runs.
  fakeSystemd = symlinkJoin {
    name = "fake-systemd";
    paths = [
      (writeShellScriptBin "systemctl" ''
        case $2 in
          list-units) ls "$UNITS" ;;
          stop) rm -f "$UNITS/$3" ;;
        esac
      '')
      (writeShellScriptBin "systemd-run" ''
        for arg; do
          case $arg in --unit=*) touch "$UNITS/''${arg#--unit=}.timer" ;; esac
        done
      '')
    ];
  };
  # Store and URL paths are baked into the scripts, so they name the Linux sandbox's build dir.
  alarm = callPackage ../alarm {
    store = "/build/store";
    systemd = fakeSystemd;
  };
  gcal-alarms = callPackage ./. {
    inherit alarm;
    urlFile = "/build/url";
  };
  # Today is Wednesday 2026-11-25; the tests run at 08:00 UTC.
  fixture = writeText "calendar.ics" ''
    BEGIN:VCALENDAR
    VERSION:2.0
    PRODID:-//test//EN
    BEGIN:VEVENT
    UID:oneoff@test
    DTSTART:20261125T100000Z
    DTEND:20261125T110000Z
    SUMMARY:Linear algebra
    END:VEVENT
    BEGIN:VEVENT
    UID:weekly@test
    DTSTART:20261104T120000Z
    DTEND:20261104T130000Z
    RRULE:FREQ=WEEKLY
    SUMMARY:Physics lab
    END:VEVENT
    BEGIN:VEVENT
    UID:exdate@test
    DTSTART:20261104T140000Z
    DTEND:20261104T150000Z
    RRULE:FREQ=WEEKLY
    EXDATE:20261125T140000Z
    SUMMARY:Excepted today
    END:VEVENT
    BEGIN:VEVENT
    UID:allday@test
    DTSTART;VALUE=DATE:20261125
    DTEND;VALUE=DATE:20261126
    SUMMARY:All-day
    END:VEVENT
    BEGIN:VEVENT
    UID:moved@test
    DTSTART:20261104T150000Z
    DTEND:20261104T160000Z
    RRULE:FREQ=WEEKLY
    SUMMARY:Seminar
    END:VEVENT
    BEGIN:VEVENT
    UID:moved@test
    RECURRENCE-ID:20261125T150000Z
    DTSTART:20261125T163000Z
    DTEND:20261125T173000Z
    SUMMARY:Seminar
    END:VEVENT
    BEGIN:VEVENT
    UID:zoned@test
    DTSTART;TZID=Europe/Berlin:20261125T190000
    DTEND;TZID=Europe/Berlin:20261125T200000
    SUMMARY:Standup
    END:VEVENT
    BEGIN:VEVENT
    UID:floating@test
    DTSTART:20261125T200000
    DTEND:20261125T210000
    SUMMARY:Floating
    END:VEVENT
    BEGIN:VEVENT
    UID:early@test
    DTSTART:20261126T000500Z
    DTEND:20261126T010000Z
    SUMMARY:Night shift
    END:VEVENT
    BEGIN:VEVENT
    UID:past@test
    DTSTART:20261125T070000Z
    DTEND:20261125T073000Z
    SUMMARY:Already started
    END:VEVENT
    BEGIN:VEVENT
    UID:tomorrow@test
    DTSTART:20261126T100000Z
    DTEND:20261126T110000Z
    SUMMARY:Tomorrow
    END:VEVENT
    BEGIN:VEVENT
    UID:cancelled@test
    DTSTART:20261125T130000Z
    DTEND:20261125T140000Z
    STATUS:CANCELLED
    SUMMARY:Cancelled
    END:VEVENT
    END:VCALENDAR
  '';
in
runCommandLocal "gcal-alarms-tests"
  {
    nativeBuildInputs = [
      alarm
      gcal-alarms
      jq
      libfaketime
    ];
  }
  ''
    export HOME=$PWD/home TZ=UTC UNITS=/build/unitsA
    mkdir -p "$HOME" /build/store /build/unitsA /build/unitsB
    fail=0
    expect() {
      if [ "$1" != "$2" ]; then
        printf 'FAIL %s:\n  got      %s\n  expected %s\n' "$3" "$1" "$2"
        fail=1
      fi
    }
    on() { faketime "$1" "''${@:2}"; }
    # Every alarm file with its inode, so a rewrite with the same bytes still shows.
    snapshot() { (cd /build/store && for f in *; do printf '%s %s %s\n' "$f" "$(stat -c %i "$f")" "$(tr '\n' ' ' <"$f")"; done); }
    gcal() { alarm ls --json | jq -r '.[] | select(.source == "gcal") | "\(.at | strftime("%H:%M")) \(.label)"'; }

    cp ${fixture} /build/calendar.ics
    echo file:///build/calendar.ics >/build/url
    hand=$(on '2026-11-25 08:00:00' alarm 20:00 dentist | cut -f1)
    hand_file=$(cat "/build/store/$hand")

    on '2026-11-25 08:00:00' gcal-alarms
    expect "$(gcal | tr '\n' ';')" "09:50 Linear algebra;11:50 Physics lab;16:20 Seminar;17:50 Standup;19:50 Floating;23:55 Night shift;" \
      "one alarm 10 min before each timed, uncancelled, unexcepted, upcoming occurrence whose alarm falls today"

    before=$(snapshot)
    on '2026-11-25 08:05:00' gcal-alarms
    expect "$(snapshot)" "$before" "a second run changes nothing"

    hostA=$(snapshot | cut -d' ' -f1,3-)
    find /build/store -type f ! -name "$hand" -delete
    on '2026-11-25 08:30:00' gcal-alarms
    expect "$(snapshot | cut -d' ' -f1,3-)" "$hostA" "another host's run writes the same files with the same bytes"

    sed -i '/UID:oneoff@test/,/END:VEVENT/{/SUMMARY/s/.*/SUMMARY:Linear algebra II/}' /build/calendar.ics
    on '2026-11-25 08:30:00' gcal-alarms
    expect "$(gcal | head -n1)" "09:50 Linear algebra II" "a renamed event relabels its alarm"

    awk '/BEGIN:VEVENT/ { ev = 1; b = "" } ev { b = b $0 "\n" } !ev { print } /END:VEVENT/ { ev = 0; if (b !~ /UID:weekly@test/) printf "%s", b }' \
      /build/calendar.ics >/build/cal.tmp && mv /build/cal.tmp /build/calendar.ics
    on '2026-11-25 08:30:00' gcal-alarms
    expect "$(gcal | tr '\n' ';')" "09:50 Linear algebra II;16:20 Seminar;17:50 Standup;19:50 Floating;23:55 Night shift;" \
      "a removed event's alarm is removed"
    expect "$(cat "/build/store/$hand")" "$hand_file" "the hand-set alarm is untouched"
    if on '2026-11-25 08:30:00' alarm add --id "$hand" --source gcal 21:00 x 2>/dev/null; then
      echo "FAIL alarm add --id refuses to replace an alarm another source set"
      fail=1
    fi

    seminar=$(alarm ls --json | jq -r '.[] | select(.label == "Seminar") | .id')
    UNITS=/build/unitsB on '2026-11-25 08:30:00' alarm sync
    expect "$(ls /build/unitsA /build/unitsB | grep -c "$seminar")" 2 "both hosts have a timer for the seminar"
    on '2026-11-25 08:30:00' alarm rm "$seminar"
    marker=$(snapshot | grep "^$seminar")
    for host in A B; do
      UNITS=/build/units$host on '2026-11-25 09:00:00' gcal-alarms || { echo "FAIL host $host's run succeeds"; fail=1; }
      UNITS=/build/units$host on '2026-11-25 09:00:00' alarm sync
      expect "$(gcal | grep -c Seminar)" 0 "a cancelled alarm stays cancelled after host $host's run"
      expect "$(ls /build/units$host | grep -c "$seminar")" 0 "and has no timer on host $host"
    done
    sed -i 's/^SUMMARY:Seminar/SUMMARY:Seminar II/' /build/calendar.ics
    on '2026-11-25 09:00:00' gcal-alarms || { echo "FAIL a run over a renamed cancelled event succeeds"; fail=1; }
    expect "$(snapshot | grep "^$seminar")" "$marker" "renaming its event leaves it cancelled"

    sed -i 's/^DTSTART:20261125T163000Z/DTSTART:20261125T170000Z/' /build/calendar.ics
    on '2026-11-25 09:00:00' gcal-alarms
    expect "$(gcal | grep Seminar)" "16:50 Seminar II" "moving its event sets an alarm at the new time"
    expect "$(snapshot | grep "^$seminar")" "$marker" "and keeps the old time's marker"
    on '2026-11-25 16:20:00' alarm sync
    expect "$(ls /build/store | grep -c "$seminar")" 0 "until that time has passed"

    before=$(snapshot)
    echo http://127.0.0.1:9/calendar.ics >/build/url
    if on '2026-11-25 08:30:00' gcal-alarms 2>/dev/null; then
      echo "FAIL an unreachable feed exits non-zero"
      fail=1
    fi
    expect "$(snapshot)" "$before" "an unreachable feed leaves the store unchanged"
    echo file:///build/calendar.ics >/build/url
    echo garbage >/build/calendar.ics
    on '2026-11-25 08:30:00' gcal-alarms 2>/dev/null || true
    expect "$(snapshot)" "$before" "an unparseable feed leaves the store unchanged"

    if [ "$fail" != 0 ]; then exit 1; fi
    touch $out
  ''
