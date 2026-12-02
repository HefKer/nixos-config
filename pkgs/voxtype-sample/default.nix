{
  coreutils,
  pipewire,
  writeShellApplication,
}:
writeShellApplication {
  name = "voxtype-sample";
  runtimeInputs = [
    coreutils
    pipewire
  ];
  text = ''
    if [ $# -gt 1 ] || [[ ''${1-} == -* || ''${1-} == */* ]]; then
      echo "Usage: voxtype-sample [NAME]   records the default source until Ctrl-C into voxtype-compare's samples" >&2
      exit 2
    fi
    dir="''${XDG_STATE_HOME:-$HOME/.local/state}/voxtype/samples"
    file="$dir/''${1:-$(date +%Y-%m-%dT%H%M%S)}"
    file="''${file%.wav}.wav"
    umask 077
    mkdir -p "$dir"
    if [ -e "$file" ]; then
      echo "voxtype-sample: $file exists" >&2
      exit 1
    fi
    echo "Recording the default source (as voxtype does) to $file; Ctrl-C stops." >&2
    # Ctrl-C reaches pw-record, which closes the WAV; the trap keeps this script running past it.
    trap : INT
    pw-record --rate 16000 --channels 1 --format s16 "$file" || true
    trap - INT
    # A bare 44-byte WAV header means pw-record captured nothing.
    if [ ! -f "$file" ] || [ "$(stat -c %s "$file")" -le 44 ]; then
      rm -f "$file"
      echo "voxtype-sample: nothing recorded" >&2
      exit 1
    fi
    echo "Saved $file. Compare models on it: nix run ~/nixos#voxtype-compare -- \"$file\"" >&2
  '';
}
