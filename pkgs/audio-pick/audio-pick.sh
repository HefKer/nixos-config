# Picks an output in fuzzel (hardware sinks and network ones like the phone speaker) and makes it the default (streams following it move along), then chimes on it so the ear confirms the pick; `audio-pick NODE-NAME` skips the menu, which is what repeat replays.

sinks="$(pw-dump | jq -r '
  (.[] | select(.type == "PipeWire:Interface:Metadata" and .props["metadata.name"] == "default")
  | .metadata[] | select(.key == "default.audio.sink") | .value.name) as $cur
  | [.[] | select(.info.props["media.class"] == "Audio/Sink"
      and (.info.props["device.api"] == "alsa" or .info.props["node.network"] == true))
  | {id, name: .info.props["node.name"], desc: .info.props["node.description"]}] | sort_by(.desc)[]
  | "\(.id)\t\(.name)\t\(if .name == $cur then "● " else "   " end)\(.desc)"')"

if [ -z "$sinks" ]; then
  notify-send -a audio "No audio output"
  exit 0
fi

if [ $# -gt 0 ]; then
  pick="$(awk -F'\t' -v n="$1" '$2 == n' <<<"$sinks")"
  [ -n "$pick" ] || { notify-send -a audio "Audio output gone" "$1"; exit 0; }
else
  i="$(cut -f3 <<<"$sinks" | fuzzel --dmenu --index --prompt "audio: ")" || exit 0
  # Text typed without a match comes back as -1.
  [[ $i =~ ^[0-9]+$ ]] || exit 0
  pick="$(sed -n "$((i + 1))p" <<<"$sinks")"
fi

IFS=$'\t' read -r id name desc <<<"$pick"
desc=${desc#● }
desc=${desc#   }
wpctl set-default "$id"
# Targeted at the new sink by name, not the default, so it can't land on the old one while the switch settles.
pw-play --target "$name" "$chime" &
notify-send -a audio "Audio: $desc"
repeat record audio-pick "$name"
