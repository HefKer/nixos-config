# Prints the adb serial of the phone, connecting over Tailscale first if needed.
# The phone is the tailnet's online Android peer, unless PHONE_HOST names one.
# With no such peer (another VPN holds the phone's one VPN slot), it tries the
# phone's Wi-Fi address as last seen, which only answers at home.
lan_cache=${XDG_STATE_HOME:-$HOME/.local/state}/phone/lan-address
on_lan=
if [ -n "${PHONE_HOST:-}" ]; then
  host=$PHONE_HOST
  ip=$(tailscale ip -4 "$host") || { echo "phone-connect: $host not on the tailnet" >&2; exit 1; }
else
  host="the Android peer"
  ip=$(tailscale status --json | jq -r '[.Peer[] | select(.OS == "android" and .Online)][0].TailscaleIPs[0] // empty')
  if [ -z "$ip" ]; then
    read -r ip lan_mac 2>/dev/null <"$lan_cache" || { echo "phone-connect: no online Android peer on the tailnet, and no Wi-Fi address learned yet" >&2; exit 1; }
    host="the phone's last Wi-Fi address $ip"
    on_lan=1
  fi
fi

ready() { [ "$(timeout 5 adb -s "$1" get-state 2>/dev/null)" = device ]; }

# Records the phone's Wi-Fi address and MAC, the MAC as this host's neighbour table sees it,
# so the fallback above only scans a host on this link that answers as the phone.
# Refreshed at most hourly; a phone on another link, or with no Wi-Fi, records nothing.
learn() {
  local lan mac
  [ -z "$(find "$lan_cache" -mmin -60 2>/dev/null)" ] || return 0
  lan=$(timeout 5 adb -s "$1" shell ip -4 -o addr show wlan0 2>/dev/null | awk '{sub(/\/.*/, "", $4); print $4}')
  [ -n "$lan" ] || return 0
  timeout 1 bash -c ": >/dev/tcp/$lan/5555" 2>/dev/null || true # fills the neighbour table
  mac=$(ip neigh show "$lan" | awk '/lladdr/ {print $5}')
  [ -n "$mac" ] || return 0
  mkdir -p "${lan_cache%/*}"
  echo "$lan $mac" >"$lan_cache"
}

# The device's own serial, the same under every name adb lists it by, or nothing. Reads no stdin, so it runs inside a `while read` loop.
serialno() { timeout 5 adb -s "$1" shell getprop ro.serialno </dev/null 2>/dev/null | tr -d '\r' || true; }

other_entries() { adb devices | awk -v keep="$1" '$1 != "List" && $1 != "*" && $2 != "" && $1 != keep {print $1, $2}'; }

# Whether entry $1 is the phone whose serial tidy holds in $self.
is_phone() { [ "${1%:*}" = "$ip" ] || { [ -n "$self" ] && [ "$(serialno "$1")" = "$self" ]; }; }

# Drops entries that aren't working devices and the phone's other entries (other ports, its other address, adb's mDNS name), so plain `adb` targets the phone; a healthy different device stays and is warned of.
tidy() {
  local self entry state
  self=$(serialno "$1")
  other_entries "$1" | while read -r entry state; do
    if [ "$state" != device ] || is_phone "$entry"; then adb disconnect "$entry" >/dev/null 2>&1 || true; fi
  done
  other_entries "$1" | while read -r entry state; do
    [ "$state" = device ] || continue
    # A USB entry, or one adb won't disconnect by name, outlives the pass above.
    if is_phone "$entry"; then
      echo "phone-connect: adb still lists the phone as $entry too, so plain adb is ambiguous: use ANDROID_SERIAL=$1 or adb -s $1" >&2
    else
      echo "phone-connect: another adb device ($entry) is connected, so plain adb is ambiguous: use ANDROID_SERIAL=$1 or adb -s $1" >&2
    fi
  done
}
found() { learn "$1"; tidy "$1"; echo "$1"; exit 0; }

# Drop dead entries left by a reboot or a port change, so `adb devices` stays unambiguous.
adb devices | awk -v ip="$ip" 'index($1, ip ":") == 1 && $2 != "device" {print $1}' |
  while read -r stale; do adb disconnect "$stale" >/dev/null; done

fixed="$ip:5555"
timeout 5 adb connect "$fixed" >/dev/null 2>&1 || true
if ready "$fixed"; then found "$fixed"; fi

# The connect above filled the neighbour table: a different MAC means the address now
# belongs to another device, or this host is away from home, so it isn't scanned.
if [ -n "$on_lan" ] && [ "$(ip neigh show "$ip" | awk '/lladdr/ {print $5}')" != "$lan_mac" ]; then
  echo "phone-connect: no online Android peer on the tailnet, and $ip is not the phone on this network" >&2
  exit 1
fi

# Wireless debugging listens on a random port that changes whenever it restarts.
# Other apps listen up here too, and adb connect hangs on them; `|| true` keeps
# errexit from ending the scan at the first one.
ports=$(nmap -Pn -sT -T4 --open -p 30000-65535 "$ip" -oG - | grep -o '[0-9]*/open' | cut -d/ -f1)
for port in $ports; do
  serial="$ip:$port"
  timeout 5 adb connect "$serial" >/dev/null 2>&1 || true
  if ready "$serial"; then
    adb -s "$serial" tcpip 5555 >/dev/null
    for _ in 1 2 3 4 5; do
      sleep 1
      timeout 5 adb connect "$fixed" >/dev/null 2>&1 || true
      if ready "$fixed"; then found "$fixed"; fi
    done
    found "$serial"
  fi
  adb disconnect "$serial" >/dev/null 2>&1 || true
done

echo "phone-connect: no adb on $host; Wireless debugging is off or the phone left Wi-Fi" >&2
exit 1
