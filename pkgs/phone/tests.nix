{
  callPackage,
  runCommandLocal,
  writeShellScriptBin,
}:
let
  # Holds settings as files $PHONE/<namespace>/<key>, devices as $PHONE/devices lines "<serial> <state> [<ro.serialno>, else <serial>]", and logs disconnects in $PHONE/disconnected; entries listed in $PHONE/sticky refuse to disconnect.
  fakeAdb = writeShellScriptBin "adb" ''
    serial=
    [ "$1" = -s ] && { serial=$2; shift 2; }
    case $1 in
      devices)
        echo "List of devices attached"
        awk '{print $1 "\t" $2}' "$PHONE/devices"
        exit 0
        ;;
      connect)
        grep -q "^$2 " "$PHONE/devices" || echo "$2 device" >>"$PHONE/devices"
        exit 0
        ;;
      disconnect)
        echo "$2" >>"$PHONE/disconnected"
        grep -qxF "$2" "$PHONE/sticky" 2>/dev/null && exit 1
        sed -i "/^$2 /d" "$PHONE/devices"
        exit 0
        ;;
      get-state)
        state=$(awk -v s="$serial" '$1 == s {print $2}' "$PHONE/devices")
        [ -n "$state" ] || exit 1
        echo "$state"
        exit 0
        ;;
    esac
    if [ "$*" = "shell getprop ro.serialno" ]; then
      grep -qxF "$serial" "$PHONE/no-getprop" 2>/dev/null && exit 1
      awk -v s="$serial" '$1 == s {print ($3 == "" ? $1 : $3)}' "$PHONE/devices"
      exit 0
    fi
    [ "$1" = shell ] && shift
    eval "set -- $*"
    file=$PHONE/$3/$4
    case $2 in
      get)
        if [ -e "$PHONE/drops-after-put" ] && [ -e "$PHONE/put" ]; then exit 1; fi
        if [ -e "$file" ]; then cat "$file"; else echo null; fi
        ;;
      put)
        if [ -e "$PHONE/read-only" ]; then exit 0; fi
        touch "$PHONE/put"
        mkdir -p "$PHONE/$3"
        printf '%s\n' "$5" >"$file"
        ;;
      delete)
        rm -f "$file"
        echo "Deleted 1 rows"
        ;;
    esac
  '';

  # Knows a peer only as the file $PHONE/peers/<address>, which holds its OS.
  fakeTailscale = writeShellScriptBin "tailscale" ''
    [ "$1 $2 $3" = "ip -4 phone" ] && { echo 100.64.0.2; exit 0; }
    [ "$1 $2" = "whois --json" ] && [ -e "$PHONE/peers/$3" ] || exit 1
    printf '{"Node":{"Hostinfo":{"OS":"%s"}}}\n' "$(cat "$PHONE/peers/$3")"
  '';

  phone = callPackage ./. {
    android-tools = fakeAdb;
    tailscale = fakeTailscale;
    nmap = null;
    baseline.settings = {
      global = {
        base_flag = "1";
        base_unmanaged = null;
      };
      secure.base_list.contains = [
        "vpn"
        "nfc"
      ];
    };
  };
in
runCommandLocal "phone-tests" { nativeBuildInputs = [ phone ]; } ''
  export HOME=$PWD/home PHONE=$PWD/phone ANDROID_SERIAL=fake:5555
  mkdir -p "$HOME" "$PHONE"
  journal=$HOME/.local/state/phone/journal.tsv
  fail=0
  expect() {
    if [ "$1" != "$2" ]; then
      printf 'FAIL %s:\n  got      %s\n  expected %s\n' "$3" "$1" "$2"
      fail=1
    fi
  }
  # The journal without its timestamp column.
  entries() { cut -f2- "$journal"; }

  expect "$(phone-set system font_scale 1.3)" "system font_scale: null -> 1.3" "a change prints old and new"
  expect "$(cat "$PHONE/system/font_scale")" "1.3" "the value reaches the phone"
  expect "$(entries)" $'system\tfont_scale\tnull\t1.3' "an unset key is journalled as null"
  expect "$(cut -f1 "$journal" | grep -cE '^[0-9]{4}-[0-9]{2}-[0-9]{2}T')" 1 "an entry starts with its timestamp"

  phone-set system font_scale 1.0 >/dev/null
  expect "$(entries | tail -n1)" $'system\tfont_scale\t1.3\t1.0' "a second change journals the value it replaced"

  phone-set system font_scale --delete >/dev/null
  expect "$(entries | tail -n1)" $'system\tfont_scale\t1.0\tnull' "a delete journals the value it removed"
  [ ! -e "$PHONE/system/font_scale" ] || { echo "FAIL --delete left the key"; fail=1; }

  phone-set secure note "it's a; \$(touch pwned)"$'\t'"tab" >/dev/null
  expect "$(cat "$PHONE/secure/note")" "it's a; \$(touch pwned)"$'\t'"tab" "a value passes the phone's shell untouched"
  expect "$(entries | tail -n1)" $'secure\tnote\tnull\tit\'s a; $(touch pwned)\\ttab' "a tab in a value is escaped in the journal"

  before=$(wc -l <"$journal")
  touch "$PHONE/read-only"
  if phone-set global mode 2 >/dev/null 2>&1; then echo "FAIL a change the phone dropped exits 0"; fail=1; fi
  expect "$(entries | tail -n1)" $'global\tmode\tnull\tnull' "a dropped change is journalled as what the phone holds"
  rm "$PHONE/read-only"

  rm -f "$PHONE/put"
  touch "$PHONE/drops-after-put"
  if phone-set global mode 3 >/dev/null 2>&1; then echo "FAIL a change that couldn't be read back exits 0"; fail=1; fi
  expect "$(entries | tail -n1)" $'global\tmode\tnull\tunknown, asked for 3' "a change adb dropped after applying is still journalled with its old value"
  rm "$PHONE/drops-after-put"
  before=$((before + 1))

  for bad in "" "bogus key v" "system key" "system key v extra"; do
    # shellcheck disable=SC2086
    if phone-set $bad >/dev/null 2>&1; then echo "FAIL usage accepted: $bad"; fail=1; fi
  done
  expect "$(wc -l <"$journal")" "$((before + 1))" "a usage error journals nothing"

  context=$HOME/.local/state/phone/context.tsv
  mkdir -p "$PHONE/peers"
  echo android >"$PHONE/peers/100.64.0.2"
  echo linux >"$PHONE/peers/100.64.0.3"
  # Sends one request as the socket unit would and prints the status line: request METHOD PATH BODY [SENDER]
  request() {
    printf '%s %s HTTP/1.1\r\nHost: desktop\r\nContent-Length: %s\r\n\r\n%s' "$1" "$2" "''${#3}" "$3" |
      REMOTE_ADDR=''${4-100.64.0.2} phone-context receive 2>/dev/null | head -n1 | tr -d '\r'
  }
  post() { request POST /context "$@"; }
  # The state without its two timestamp columns.
  heard() { cut -f1,2 "$context" | tr '\t\n' '= '; }

  if phone-context >/dev/null 2>&1; then echo "FAIL no state yet exits 0"; fail=1; fi
  expect "$(phone-context place 2>/dev/null)" unknown "a key reads unknown before the phone's first post"

  expect "$(post 'power=plugged&place=home&interrupt=all')" "HTTP/1.1 200 OK" "the phone's post is accepted"
  expect "$(heard)" "power=plugged place=home dnd=off " "all three facts are recorded, interrupt mode as dnd"
  ts='[0-9-]{10}T[0-9:]{8}Z'
  expect "$(cut -f3,4 "$context" | grep -cE "^$ts"$'\t'"$ts\$")" 3 "each fact carries since and heard timestamps"
  expect "$(phone-context place)" home "a key prints its value"
  expect "$(phone-context dnd)" off "interrupt mode all is dnd off"
  expect "$(phone-context)" $'power\tplugged\tfor 0m\nplace\thome\tfor 0m\ndnd\toff\tfor 0m\nheard 0m ago' "no key prints every fact with its age"

  expect "$(post 'interrupt=none&place=away&power=unplugged')" "HTTP/1.1 200 OK" "pairs come in any order"
  expect "$(heard)" "power=unplugged place=away dnd=silence " "and the file keeps its own order"

  before=$(cat "$context")
  expect "$(post 'power=plugged&place=home&interrupt=all' 100.64.0.3)" "HTTP/1.1 403 Forbidden" "a tailnet peer that is not the phone is refused"
  expect "$(post 'power=plugged&place=home&interrupt=all' 100.64.0.9)" "HTTP/1.1 403 Forbidden" "an address Tailscale does not know is refused"
  for bad in 'power=%ContextPower&place=home&interrupt=all' 'power=plugged&place=home&interrupt=$(touch pwned)' \
    'power=plugged&place=home' 'power=plugged&power=unplugged&place=home&interrupt=all' \
    'power=plugged&place=home&interrupt=all&run=reboot' 'power=on&place=home&interrupt=all' ""; do
    expect "$(post "$bad")" "HTTP/1.1 400 Bad Request" "refused: $bad"
  done
  expect "$(request GET /context "")" "HTTP/1.1 405 Method Not Allowed" "only POST is answered"
  expect "$(request POST /run 'power=plugged&place=home&interrupt=all')" "HTTP/1.1 404 Not Found" "only /context is answered"
  expect "$(post "$(printf 'power=plugged&place=home&interrupt=all&%0100d' 0)")" "HTTP/1.1 413 Content Too Large" "a long body is refused unread"
  expect "$(cat "$context")" "$before" "a refused post changes nothing"
  [ ! -e pwned ] || { echo "FAIL a posted value was run"; fail=1; }

  printf 's3cret\n' >"$PHONE/token"
  # Sends one post as the LAN socket unit would, from an address Tailscale vouches for as the phone: lan TOKEN-HEADER BODY [TOKEN-FILE]
  lan() {
    printf 'POST /context HTTP/1.1\r\nHost: 192.168.8.2\r\n%sContent-Length: %s\r\n\r\n%s' "$1" "''${#2}" "$2" |
      REMOTE_ADDR=100.64.0.2 phone-context receive --token-file "''${3-$PHONE/token}" 2>"$PHONE/lan-stderr" | head -n1 | tr -d '\r'
  }
  for bad in "" $'Authorization: Bearer s3cre\r\n' $'Authorization: Bearer s3cret!\r\n' $'Authorization: s3cret\r\n'; do
    expect "$(lan "$bad" 'power=plugged&place=home&interrupt=all')" "HTTP/1.1 403 Forbidden" "a LAN post is refused with token header: ''${bad%$'\r\n'}"
  done
  expect "$(grep -c 'refused a post from 100.64.0.2: missing or wrong token' "$PHONE/lan-stderr")" 1 "a refused LAN post is logged"
  expect "$(grep -c s3cret "$PHONE/lan-stderr")" 0 "and the log holds no token"
  expect "$(lan $'Authorization: Bearer s3cret\r\n' 'power=plugged&place=home&interrupt=all' "$PHONE/none")" "HTTP/1.1 403 Forbidden" "a LAN post is refused while the token file is missing"
  : >"$PHONE/empty-token"
  expect "$(lan $'Authorization: Bearer \r\n' 'power=plugged&place=home&interrupt=all' "$PHONE/empty-token")" "HTTP/1.1 403 Forbidden" "an empty token matches nothing"
  expect "$(cat "$context")" "$before" "a refused LAN post changes nothing"
  expect "$(lan $'authorization:Bearer s3cret\r\n' 'power=plugged&place=home&interrupt=all')" "HTTP/1.1 200 OK" "a LAN post with the token is accepted"
  expect "$(heard)" "power=plugged place=home dnd=off " "and recorded like a tailnet one"
  expect "$(lan $'Authorization: Bearer s3cret\r\n' 'power=on&place=home&interrupt=all')" "HTTP/1.1 400 Bad Request" "a LAN post's body is held to the same keys"

  stamp() { date -u -d "$1" +%FT%TZ; }
  old=$(stamp '2 hours ago')
  printf '%s\t%s\t%s\t%s\n' power plugged "$old" "$(stamp '10 minutes ago')" place home "$old" "$(stamp '10 minutes ago')" \
    dnd off "$old" "$(stamp '10 minutes ago')" >"$context"
  expect "$(phone-context)" $'power\tplugged\tfor 2h 0m\nplace\thome\tfor 2h 0m\ndnd\toff\tfor 2h 0m\nheard 10m ago' "ages count from since and heard"
  post 'power=unplugged&place=home&interrupt=all' >/dev/null
  expect "$(cut -f1,3 "$context" | grep -c "$old")" 2 "a repeated value keeps its since"
  expect "$(grep -c $'^power\tunplugged\t'"$old" "$context")" 0 "a changed value gets a new one"

  printf '%s\t%s\t%s\t%s\n' power plugged "$old" "$old" place home "$old" "$old" dnd off "$old" "$old" >"$context"
  expect "$(phone-context place || true)" unknown "a key reads unknown once the phone has been silent past the max age"
  if phone-context place >/dev/null; then echo "FAIL stale state exits 0"; fail=1; fi
  expect "$(phone-context | tail -n1)" "heard 2h 0m ago: stale, the phone may have changed since" "the full listing says it is stale"
  expect "$(phone-context --max-age 10000 place)" home "--max-age widens what counts as fresh"

  for bad in "bogus" "place dnd" "--max-age" "--max-age soon" "receive now" "receive --token-file"; do
    # shellcheck disable=SC2086
    if phone-context $bad >/dev/null 2>&1; then echo "FAIL usage accepted: $bad"; fail=1; fi
  done
  if phone-context receive --token-file "" </dev/null >/dev/null 2>&1; then echo "FAIL an empty --token-file fell back to the tailnet check"; fail=1; fi

  if phone-baseline --check >/dev/null; then echo "FAIL --check exits 0 on drift"; fail=1; fi
  expect "$(phone-baseline --check || true)" $'global base_flag holds \'null\', baseline \'1\'\nsecure base_list lacks nfc,vpn' "--check prints one line per drifted setting"
  [ ! -e "$PHONE/global/base_flag" ] || { echo "FAIL --check changed the phone"; fail=1; }

  before=$(wc -l <"$journal")
  phone-baseline >/dev/null
  expect "$(cat "$PHONE/global/base_flag") $(cat "$PHONE/secure/base_list")" "1 nfc,vpn" "applying sets what drifted"
  expect "$(entries | tail -n2)" $'global\tbase_flag\tnull\t1\nsecure\tbase_list\tnull\tnfc,vpn' "and journals each change"
  [ ! -e "$PHONE/global/base_unmanaged" ] || { echo "FAIL a null setting was applied"; fail=1; }
  expect "$(phone-baseline --check)" "" "--check is silent once the phone holds its baseline"
  phone-baseline >/dev/null
  expect "$(wc -l <"$journal")" "$((before + 2))" "applying again changes nothing"

  echo "rotate,vpn,rotate" >"$PHONE/secure/base_list"
  expect "$(phone-baseline --check || true)" "secure base_list lacks nfc" "entries the phone added to a list are not drift"
  phone-baseline >/dev/null
  expect "$(cat "$PHONE/secure/base_list")" "rotate,vpn,rotate,nfc" "applying appends to a list and keeps the phone's entries"

  echo "rotate,vpn," >"$PHONE/secure/base_list"
  phone-baseline >/dev/null
  expect "$(cat "$PHONE/secure/base_list")" "rotate,vpn,nfc" "a list the phone left ending in a comma gains no empty entry"

  status=0
  (unset ANDROID_SERIAL; phone-baseline --check >/dev/null 2>&1) || status=$?
  expect "$status" 3 "a phone out of reach exits 3, which --check never uses for drift"

  if phone-baseline --bogus >/dev/null 2>&1; then echo "FAIL phone-baseline accepted --bogus"; fail=1; fi

  for bad in "" "24:00" "7:60" "0730" "--list 07:30" "--days 07:30" "--days someday 07:30" "--repeat mon 07:30" "--tts 07:30"; do
    status=0
    # shellcheck disable=SC2086
    phone-alarm $bad >/dev/null 2>&1 || status=$?
    expect "$status" 2 "phone-alarm refuses: $bad"
  done
  expect "$(phone-alarm --tts 07:30 2>&1)" "phone-alarm: NFC Alarm Clock takes text-to-speech from its default alarm, not the intent; turn it on in the alarm's card under Options, Settings" "an option the app ignores is named, not dropped"
  status=0
  (unset ANDROID_SERIAL; phone-alarm 07:30 >/dev/null 2>&1) || status=$?
  expect "$status" 3 "phone-alarm exits 3 with the phone out of reach"
  status=0
  phone-alarm 07:30 >/dev/null 2>"$PHONE/stderr" || status=$?
  expect "$status:$(cat "$PHONE/stderr")" "1:phone-alarm: NFC Alarm Clock (com.nfcalarmclock) isn't installed on the phone" "phone-alarm fails clearly without the app"

  # phone-connect with PHONE_HOST=phone, which the fake tailscale puts at 100.64.0.2.
  connect() { PHONE_HOST=phone phone-connect 2>"$PHONE/stderr"; }

  printf '%s\n' "100.64.0.2:5555 device" "100.64.0.2:41234 device" "otherhost:5555 offline" "emulator-5554 device" >"$PHONE/devices"
  rm -f "$PHONE/disconnected"
  expect "$(connect)" "100.64.0.2:5555" "the serial is still printed with a stranger on adb"
  expect "$(sort "$PHONE/disconnected" | tr '\n' ' ')" "100.64.0.2:41234 otherhost:5555 " "the phone's other port and an offline entry elsewhere are disconnected"
  expect "$(cut -d' ' -f1 "$PHONE/devices" | tr '\n' ' ')" "100.64.0.2:5555 emulator-5554 " "a healthy device on another serial stays"
  expect "$(grep -c ANDROID_SERIAL "$PHONE/stderr")" 1 "and phone-connect warns that plain adb is ambiguous"

  printf '%s\n' "100.64.0.2:5555 device" "100.64.0.2:41234 device" >"$PHONE/devices"
  expect "$(connect)" "100.64.0.2:5555" "the serial is printed with only phone entries"
  expect "$(cut -d' ' -f1 "$PHONE/devices")" "100.64.0.2:5555" "only the chosen serial remains"
  expect "$(cat "$PHONE/stderr")" "" "and there is no warning"

  printf '%s\n' "100.64.0.2:5555 device R5PHONE" "192.168.8.2:5555 device R5PHONE" >"$PHONE/devices"
  expect "$(connect)" "100.64.0.2:5555" "the serial is printed with the phone also on its Wi-Fi address"
  expect "$(cut -d' ' -f1 "$PHONE/devices")" "100.64.0.2:5555" "the Wi-Fi address entry is disconnected"
  expect "$(cat "$PHONE/stderr")" "" "and there is no warning"

  printf '%s\n' "100.64.0.2:5555 device R5PHONE" "adb-R5PHONE-a1b2c3._adb-tls-connect._tcp device R5PHONE" >"$PHONE/devices"
  expect "$(connect)" "100.64.0.2:5555" "the serial is printed with the phone also under its mDNS name"
  expect "$(cut -d' ' -f1 "$PHONE/devices")" "100.64.0.2:5555" "the mDNS entry is disconnected, so plain adb has one target"
  expect "$(cat "$PHONE/stderr")" "" "and there is no warning"

  printf '%s\n' "100.64.0.2:5555 device R5PHONE" "R5PHONE device R5PHONE" >"$PHONE/devices"
  echo R5PHONE >"$PHONE/sticky"
  expect "$(connect)" "100.64.0.2:5555" "the serial is printed with the phone also on USB"
  expect "$(grep -c 'still lists the phone as R5PHONE.*ANDROID_SERIAL' "$PHONE/stderr")" 1 "a phone entry adb keeps is warned of as the phone"
  rm "$PHONE/sticky"

  printf '%s\n' "100.64.0.2:5555 device" "100.64.0.2:41234 device" >"$PHONE/devices"
  echo "100.64.0.2:5555" >"$PHONE/no-getprop"
  expect "$(connect)" "100.64.0.2:5555" "the serial is printed when the phone's own serial can't be read"
  expect "$(cut -d' ' -f1 "$PHONE/devices")" "100.64.0.2:5555" "and its other port is still disconnected"
  rm "$PHONE/no-getprop"

  printf '%s\n' "100.64.0.2:5555 device R5PHONE" "192.168.8.9:5555 device R5OTHER" >"$PHONE/devices"
  expect "$(connect)" "100.64.0.2:5555" "the serial is printed with a different device on the network"
  expect "$(cut -d' ' -f1 "$PHONE/devices" | tr '\n' ' ')" "100.64.0.2:5555 192.168.8.9:5555 " "the different device stays connected"
  expect "$(grep -c '192.168.8.9:5555.*ANDROID_SERIAL' "$PHONE/stderr")" 1 "and phone-connect warns of it"

  if [ "$fail" != 0 ]; then exit 1; fi
  touch $out
''
