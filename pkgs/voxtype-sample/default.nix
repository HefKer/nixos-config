{
  coreutils,
  gnugrep,
  pipewire,
  writeShellApplication,
  # One sentence per line, read aloud in order by voxtype-sample -r.
  sentences ? ./sentences.txt,
}:
writeShellApplication {
  name = "voxtype-sample";
  runtimeInputs = [
    coreutils
    gnugrep
    pipewire
  ];
  runtimeEnv.VOXTYPE_SAMPLE_SENTENCES = "${sentences}";
  text = ''
    usage() {
      echo "Usage: voxtype-sample [NAME]       records the default source until Ctrl-C into voxtype-compare's samples"
      echo "       voxtype-sample -r [PREFIX]  shows each sentence of $VOXTYPE_SAMPLE_SENTENCES to read aloud,"
      echo "                                   saving PREFIX-NN.wav and its reference PREFIX-NN.txt; rerunning"
      echo "                                   with the same PREFIX records only the sentences still missing"
    } >&2
    reading=""
    if [ "''${1-}" = -r ]; then
      reading=1
      shift
    fi
    if [ $# -gt 1 ] || [[ ''${1-} == -* || ''${1-} == */* ]]; then
      usage
      exit 2
    fi
    dir="''${XDG_STATE_HOME:-$HOME/.local/state}/voxtype/samples"
    umask 077
    mkdir -p "$dir"

    # Records FILE as voxtype does until Ctrl-C; fails, leaving no file, when nothing was captured.
    record() {
      # Ctrl-C reaches pw-record, which closes the WAV; the trap keeps this script running past it.
      trap : INT
      pw-record --rate 16000 --channels 1 --format s16 "$1" || true
      trap - INT
      # A bare 44-byte WAV header means pw-record captured nothing.
      if [ ! -f "$1" ] || [ "$(stat -c %s "$1")" -le 44 ]; then
        rm -f "$1"
        echo "voxtype-sample: nothing recorded" >&2
        return 1
      fi
    }

    if [ -n "$reading" ]; then
      prefix="''${1:-read-$(date +%Y-%m-%dT%H%M%S)}"
      total=$(grep -c . "$VOXTYPE_SAMPLE_SENTENCES" || true)
      n=0
      while IFS= read -r sentence <&3; do
        [ -n "$sentence" ] || continue
        n=$((n + 1))
        file="$dir/$prefix-$(printf %02d "$n").wav"
        [ ! -e "$file" ] || continue
        printf '\n[%d/%d] %s\n' "$n" "$total" "$sentence" >&2
        read -r -p "Enter records (Ctrl-C stops), s skips, q quits: " answer || break
        case $answer in
          q) break ;;
          s) continue ;;
        esac
        if record "$file"; then
          printf '%s\n' "$sentence" >"''${file%.wav}.txt"
        fi
      done 3<"$VOXTYPE_SAMPLE_SENTENCES"
      echo "Samples are in $dir as $prefix-NN.wav. Score models on them: nix run ~/nixos#voxtype-compare -- \"$dir/$prefix\"-*.wav" >&2
      exit 0
    fi

    file="$dir/''${1:-$(date +%Y-%m-%dT%H%M%S)}"
    file="''${file%.wav}.wav"
    if [ -e "$file" ]; then
      echo "voxtype-sample: $file exists" >&2
      exit 1
    fi
    echo "Recording the default source (as voxtype does) to $file; Ctrl-C stops." >&2
    record "$file" || exit 1
    echo "Saved $file. Compare models on it: nix run ~/nixos#voxtype-compare -- \"$file\"" >&2
  '';
}
