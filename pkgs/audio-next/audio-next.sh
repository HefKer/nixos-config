# Makes the next hardware output by node name the default (streams following it move along), then chimes on it so the ear confirms the pick.

next="$(pw-dump | jq -r '
  (.[] | select(.type == "PipeWire:Interface:Metadata" and .props["metadata.name"] == "default")
  | .metadata[] | select(.key == "default.audio.sink") | .value.name) as $cur
  | [.[] | select(.info.props["media.class"] == "Audio/Sink" and .info.props["device.api"] == "alsa")
  | {id, name: .info.props["node.name"], desc: .info.props["node.description"]}] | sort_by(.name) as $s
  | ($s | map(.name) | index($cur)) as $i
  | $s[(($i // -1) + 1) % ($s | length)] | "\(.id) \(.name) \(.desc)"')"

if [ -z "$next" ]; then
  notify-send -a audio "No audio output"
  exit 0
fi

read -r id name desc <<<"$next"
wpctl set-default "$id"
# Targeted at the new sink by name, not the default, so it can't land on the old one while the switch settles.
pw-play --target "$name" "$chime" &
notify-send -a audio "Audio: $desc"
repeat record audio-next
