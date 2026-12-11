# Sets one-shot alarms in NFC Alarm Clock through its SET_ALARM intent, or lists the enabled ones.
# Exits 2 on a usage error, 3 when the phone can't be reached, 1 when the app is missing or an alarm didn't land.
usage() {
  cat >&2 <<'EOF'
usage: phone-alarm [--label TEXT] [--days mon,tue,...] HH:MM...
       phone-alarm --list
Each alarm rings once: at its next HH:MM, or with --days once on each listed day's next HH:MM.
EOF
  exit 2
}
refuse() {
  echo "phone-alarm: $1" >&2
  exit 2
}

app=com.nfcalarmclock
label='' days='' list='' times=()
while [ $# -gt 0 ]; do
  case $1 in
    --label | -m) [ $# -ge 2 ] || usage; label=$2; shift ;;
    --days | -d) [ $# -ge 2 ] || usage; days=$2; shift ;;
    --list) list=1 ;;
    --repeat* | -r)
      refuse "NFC Alarm Clock takes repeat from its default alarm, not the intent; set the alarm with --days, then turn Repeat on in its card" ;;
    --tts*)
      refuse "NFC Alarm Clock takes text-to-speech from its default alarm, not the intent; turn it on in the alarm's card under Options, Settings" ;;
    --vibrate* | --no-vibrate) refuse "vibrate follows the app's default alarm (on)" ;;
    [0-9]:[0-5][0-9] | [01][0-9]:[0-5][0-9] | 2[0-3]:[0-5][0-9]) times+=("$1") ;;
    *) usage ;;
  esac
  shift
done
if [ -n "$list" ]; then
  [ ${#times[@]} = 0 ] && [ -z "$label$days" ] || usage
else
  [ ${#times[@]} -gt 0 ] || usage
fi

# Calendar day numbers, as AlarmClock.EXTRA_DAYS takes them.
daynums=()
if [ -n "$days" ]; then
  IFS=, read -ra names <<<"$days"
  for d in "${names[@]}"; do
    case ${d,,} in
      sun*) daynums+=(1) ;; mon*) daynums+=(2) ;; tue*) daynums+=(3) ;; wed*) daynums+=(4) ;;
      thu*) daynums+=(5) ;; fri*) daynums+=(6) ;; sat*) daynums+=(7) ;;
      *) refuse "unknown day '$d'" ;;
    esac
  done
fi

ANDROID_SERIAL=${ANDROID_SERIAL:-$(phone-connect)} || {
  echo "phone-alarm: the phone isn't reachable over adb" >&2
  exit 3
}
export ANDROID_SERIAL
phone() { adb -s "$ANDROID_SERIAL" shell "$@" </dev/null; }

# Each enabled alarm's next ring as "YYYY-MM-DD HH:MM", one line per alarm.
rings() {
  phone dumpsys alarm | { grep -A1 "tag=\*walarm\*:$app.ACTION_START_SERVICE" || true; } |
    sed -n 's/.*origWhen=\([0-9-]* [0-9]*:[0-9]*\).*/\1/p' | sort
}

if [ -n "$list" ]; then
  out=$(rings) || exit 3
  if [ -z "$out" ]; then echo "no enabled alarms"; else echo "$out"; fi
  echo "(enabled alarms' next rings only: the app shares no full list, labels or disabled alarms, and has no intent to remove one)" >&2
  exit 0
fi

[ -n "$(phone pm path --user 0 "$app")" ] || {
  echo "phone-alarm: NFC Alarm Clock ($app) isn't installed on the phone" >&2
  exit 1
}
phone input keyevent WAKEUP
if phone dumpsys window | grep -q isKeyguardShowing=true; then
  echo "phone-alarm: unlock the phone first: NFC Alarm Clock adds an intent's alarm only once its screen is showing" >&2
  exit 1
fi

read -r today now wday < <(phone date "'+%Y-%m-%d %H:%M %w'")
# Prints the date of the next HH:MM ($1) on Calendar day $2, or on any day when $2 is empty.
next_ring() {
  local i date
  for i in 0 1 2 3 4 5 6 7; do
    date=$(date -u -d "$today + $i day" +%F)
    if [ "$i" = 0 ] && [[ ! "$1" > "$now" ]]; then continue; fi
    if [ -z "$2" ] || [ $(((wday + i) % 7 + 1)) = "$2" ]; then
      echo "$date"
      return
    fi
  done
}

status=0
for t in "${times[@]}"; do
  hh=${t%:*} mm=${t#*:}
  t=$(printf %02d:%s $((10#$hh)) "$mm")
  if [ ${#daynums[@]} -gt 0 ]; then
    when=$(for n in "${daynums[@]}"; do next_ring "$t" "$n"; done | sort | head -n1)
    send_days=$(IFS=,; echo "${daynums[*]}")
  else
    when=$(next_ring "$t" "")
    # Without its one day the alarm would take the default alarm's days.
    send_days=$(($(date -u -d "$when" +%w) + 1))
  fi
  before=$(rings | grep -cxF "$when $t" || true)
  args=(-n "$app/.main.NacMainActivity" -a android.intent.action.SET_ALARM
    --ei android.intent.extra.alarm.HOUR "$((10#$hh))" --ei android.intent.extra.alarm.MINUTES "$((10#$mm))"
    --eial android.intent.extra.alarm.DAYS "$send_days" --ez android.intent.extra.alarm.SKIP_UI true)
  # adb joins its arguments into one line for the phone's shell, so the label is quoted for that shell.
  [ -n "$label" ] && args+=(--es android.intent.extra.alarm.MESSAGE "'${label//\'/\'\\\'\'}'")
  phone am start "${args[@]}" >/dev/null
  landed=
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    sleep 1
    if [ "$(rings | grep -cxF "$when $t")" -gt "$before" ]; then landed=1; break; fi
  done
  if [ -n "$landed" ]; then
    echo "set $t, first ringing $(date -u -d "$when" '+%a %F')${days:+, once on each of $days}${label:+, labelled \"$label\"}"
  else
    echo "phone-alarm: $t didn't show up in the phone's alarm schedule; check NFC Alarm Clock on the phone" >&2
    status=1
  fi
done
# The app adds the alarm of the intent it holds on every resume, so a return through Recents would add the last one again; a launcher intent replaces it.
phone am start -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -f 0x30200000 -n "$app/.main.NacMainActivity" >/dev/null
# It also opens a time picker on the newest alarm; cancelling it keeps the alarm.
phone input keyevent BACK
phone input keyevent HOME
exit $status
