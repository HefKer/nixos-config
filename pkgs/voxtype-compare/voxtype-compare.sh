usage() {
  echo "Usage: voxtype-compare [-m MODEL[,MODEL...]] [SAMPLE.wav...]"
  echo "Transcribes each sample (default: all of $samples_dir) with every model,"
  echo "printing its text, wall time (model load included) and voxtype's own transcription time."
  echo "Every dictation's audio is kept in $takes_dir, named by time and by its log entry's \"audio\"; pass any of them."
  echo "Models: $(cut -f1 "$VOXTYPE_COMPARE_MODELS" | paste -sd' ')"
}

samples_dir="${XDG_STATE_HOME:-$HOME/.local/state}/voxtype/samples"
takes_dir="${XDG_STATE_HOME:-$HOME/.local/state}/voxtype/takes"
only=""
while getopts m:h opt; do
  case $opt in
    m) only=",$OPTARG," ;;
    h) usage; exit 0 ;;
    *) usage >&2; exit 2 ;;
  esac
done
shift $((OPTIND - 1))
for model in ${only//,/ }; do
  if ! cut -f1 "$VOXTYPE_COMPARE_MODELS" | grep -qxF -- "$model"; then
    echo "voxtype-compare: unknown model $model" >&2
    usage >&2
    exit 2
  fi
done

if [ $# -eq 0 ]; then
  shopt -s nullglob
  set -- "$samples_dir"/*.wav
  shopt -u nullglob
fi
if [ $# -eq 0 ]; then
  echo "voxtype-compare: no samples in $samples_dir; record one with voxtype-sample, or pass a dictation from $takes_dir" >&2
  exit 1
fi

# voxtype finds models by name only in $XDG_DATA_HOME/voxtype/models; the user's config still applies.
export XDG_DATA_HOME="$VOXTYPE_COMPARE_DATA"
log=$(mktemp)
trap 'rm -f "$log"' EXIT

for sample; do
  echo "== $sample"
  while IFS=$'\t' read -r model bin; do
    [ -z "$only" ] || [[ $only == *",$model,"* ]] || continue
    start=$(date +%s%N)
    # voxtype prints its log lines and the text to stdout, the text last after a blank line.
    if out=$("$bin" --model "$model" transcribe "$sample" 2>"$log" </dev/null); then
      end=$(date +%s%N)
      out=$(printf '%s\n' "$out" | sed 's/\x1b\[[0-9;]*m//g')
      text=$(printf '%s\n' "$out" | awk 'seen { print; next } /^$/ { seen = 1 }')
      took=$(printf '%s\n' "$out" | grep -oi 'transcription completed in [0-9.]*[µm]*s' | awk 'NR == 1 { print $4 }' || true)
      LC_ALL=C printf '%-22s wall %5.2fs  transcribe %s\n' "$model" "$(awk -v ns=$((end - start)) 'BEGIN { print ns / 1e9 }')" "${took:-?}"
      printf '%s\n' "${text:-(no text)}" | sed 's/^/  /'
    else
      printf '%-22s failed:\n' "$model"
      { printf '%s\n' "$out"; cat "$log"; } | sed 's/\x1b\[[0-9;]*m//g' | tail -n 5 | sed 's/^/  /'
    fi
  done <"$VOXTYPE_COMPARE_MODELS"
done
