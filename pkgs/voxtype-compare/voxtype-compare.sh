usage() {
  echo "Usage: voxtype-compare [-m MODEL[,MODEL...]] [SAMPLE.wav...]"
  echo "Transcribes each sample (default: all of $samples_dir) with every model,"
  echo "printing its text, wall time (model load included) and voxtype's own transcription time."
  echo "Every dictation's audio is kept in $takes_dir, and each log entry's \"audio\" names its file; pass any of them."
  echo "A sample's reference transcript, the exact words read aloud, sits next to it as NAME.txt"
  echo "(voxtype-sample -r records such pairs); a sample with one also prints each model's word"
  echo "error rate, and the run ends with each model's mean WER over the referenced samples."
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
wanted() { [ -z "$only" ] || [[ $only == *",$1,"* ]]; }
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
scores=$(mktemp)
trap 'rm -f "$log" "$scores"' EXIT
referenced=0

for sample; do
  echo "== $sample"
  ref="" ref_file="${sample%.wav}.txt"
  if [ -s "$ref_file" ]; then
    ref=$(<"$ref_file")
    referenced=$((referenced + 1))
  fi
  while IFS=$'\t' read -r model bin; do
    wanted "$model" || continue
    start=$(date +%s%N)
    # voxtype prints its log lines and the text to stdout, the text last after a blank line.
    if out=$("$bin" --model "$model" transcribe "$sample" 2>"$log" </dev/null); then
      end=$(date +%s%N)
      out=$(printf '%s\n' "$out" | sed 's/\x1b\[[0-9;]*m//g')
      text=$(printf '%s\n' "$out" | awk 'seen { print; next } /^$/ { seen = 1 }')
      took=$(printf '%s\n' "$out" | grep -oi 'transcription completed in [0-9.]*[µm]*s' | awk 'NR == 1 { print $4 }' || true)
      wer_column=""
      if [ -n "$ref" ]; then
        read -r errors words < <(REF=$ref HYP=$text awk -f "$VOXTYPE_COMPARE_WER")
        printf '%s\t%s\t%s\n' "$model" "$errors" "$words" >>"$scores"
        wer_column=$(LC_ALL=C awk -v e="$errors" -v w="$words" 'BEGIN { printf "  WER %.1f%% (%d/%d)", w ? 100 * e / w : 0, e, w }')
      fi
      LC_ALL=C printf '%-22s wall %5.2fs  transcribe %s%s\n' "$model" "$(awk -v ns=$((end - start)) 'BEGIN { print ns / 1e9 }')" "${took:-?}" "$wer_column"
      printf '%s\n' "${text:-(no text)}" | sed 's/^/  /'
    else
      printf '%-22s failed:\n' "$model"
      { printf '%s\n' "$out"; cat "$log"; } | sed 's/\x1b\[[0-9;]*m//g' | tail -n 5 | sed 's/^/  /'
    fi
  done <"$VOXTYPE_COMPARE_MODELS"
done

if [ "$referenced" -gt 0 ]; then
  echo "== mean WER over $referenced referenced sample(s)"
  while IFS=$'\t' read -r model _; do
    wanted "$model" || continue
    LC_ALL=C awk -F'\t' -v model="$model" -v total="$referenced" '
      $1 == model { sum += $3 ? 100 * $2 / $3 : 0; n++ }
      END {
        if (n) printf "%-22s %5.1f%%", model, sum / n; else printf "%-22s     -", model
        if (n < total) printf "  (%d of %d failed)", total - n, total
        print ""
      }' "$scores"
  done <"$VOXTYPE_COMPARE_MODELS"
fi
