state_dir="${XDG_STATE_HOME:-$HOME/.local/state}/mic-scenarios"
rate=48000 sample_format=f32
# The scenario list's line being parsed, for bad().
line=0
scenarios_file="$MIC_SCENARIOS_FILE"
node="$MIC_SCENARIOS_NODE"

usage() {
  cat <<EOF
Usage: mic-scenarios [-n NODE] [-f FILE] [-r SCENARIO] [SET]
       mic-scenarios [-f FILE] -l
       mic-scenarios convert SET
Records each scenario of FILE that SET (default: today's date) still lacks,
raw from the input node NODE, before any filter chain: 48 kHz float mono,
one NAME.wav per scenario in $state_dir/SET/.
Read-aloud scenarios show sentences to read and save them beside the take as
NAME.txt, the reference voxtype-compare scores word error rate against.
A take that captured nothing is reported and not kept.
  -n NODE      the PipeWire node to record (default: $node);
               the command fails if it is absent, never using another source
  -f FILE      the scenario list (default: $scenarios_file,
               built from pkgs/mic-scenarios/scenarios.txt in ~/nixos)
  -r SCENARIO  record SCENARIO again in SET, which must be named, replacing only its take
  -l           list the scenarios and exit
The first run of a set asks for a note (preamp gain position, mic, room),
kept with the date, node and format in SET/set.info.
convert writes 16 kHz mono s16 copies with their references to SET/16k/,
what voxtype-compare reads: nix run ~/nixos#voxtype-compare -- $state_dir/SET/16k/*.wav
Sentences: $MIC_SCENARIOS_SENTENCES
EOF
}

die() {
  echo "mic-scenarios: $*" >&2
  exit 1
}

# Prints NAME<tab>SENTENCES<tab>INSTRUCTION per scenario (SENTENCES 0: no reading); dies naming a bad line.
scenarios() {
  [ -r "$scenarios_file" ] || die "can't read the scenario list $scenarios_file"
  local total name kind instruction count seen=" "
  total=$(awk 'NF { n++ } END { print n + 0 }' "$MIC_SCENARIOS_SENTENCES")
  while IFS= read -r raw || [ -n "$raw" ]; do
    line=$((line + 1))
    [[ $raw =~ ^[[:space:]]*(#|$) ]] && continue
    read -r name kind instruction <<<"$raw"
    [[ $name =~ ^[A-Za-z0-9_-]+$ ]] || bad "name '$name' may hold only letters, digits, - and _"
    [[ $seen != *" $name "* ]] || bad "$name is listed twice"
    seen+="$name "
    case $kind in
      -) count=0 ;;
      read)
        count=$total
        [ "$count" -gt 0 ] || bad "no sentences in $MIC_SCENARIOS_SENTENCES to read"
        ;;
      read:*)
        count=${kind#read:}
        [[ $count =~ ^[1-9][0-9]*$ ]] && [ "$count" -le "$total" ] \
          || bad "$kind: N must be 1 to $total, the number of sentences"
        ;;
      *) bad "kind '$kind' must be -, read or read:N" ;;
    esac
    [ -n "$instruction" ] || bad "$name has no instruction"
    printf '%s\t%s\t%s\n' "$name" "$count" "$instruction"
  done <"$scenarios_file"
  [ "$seen" != " " ] || die "no scenarios in $scenarios_file"
}

# Dies unless $1 names a set: a plain directory name under $state_dir.
check_set() {
  if [[ $1 == "" || $1 == -* || $1 == */* || $1 == . || $1 == .. ]]; then
    usage >&2
    exit 2
  fi
}

bad() { die "$scenarios_file:$line: $*"; }

# The first N non-empty sentences, one per line.
sentences() { awk -v n="$1" 'NF && ++i <= n' "$MIC_SCENARIOS_SENTENCES"; }

convert() {
  local dir=$state_dir/$1 out wav
  [ -d "$dir" ] || die "no set $1 in $state_dir"
  out=$dir/16k
  shopt -s nullglob
  local takes=("$dir"/*.wav)
  [ ${#takes[@]} -gt 0 ] || die "set $1 has no takes"
  rm -rf "$out"
  mkdir "$out"
  for wav in "${takes[@]}"; do
    sox -V1 "$wav" -r 16000 -b 16 -e signed-integer -c 1 "$out/${wav##*/}"
    [ ! -e "${wav%.wav}.txt" ] || cp "${wav%.wav}.txt" "$out/"
  done
  echo "Converted ${#takes[@]} take(s) to $out. Score models on them: nix run ~/nixos#voxtype-compare -- $out/*.wav" >&2
}

umask 077
if [ "${1-}" = convert ]; then
  [ $# -eq 2 ] || { usage >&2; exit 2; }
  check_set "$2"
  convert "$2"
  exit 0
fi

redo="" list=""
while getopts n:f:r:lh opt; do
  case $opt in
    n) node=$OPTARG ;;
    f) scenarios_file=$OPTARG ;;
    r) redo=$OPTARG ;;
    l) list=1 ;;
    h) usage; exit 0 ;;
    *) usage >&2; exit 2 ;;
  esac
done
shift $((OPTIND - 1))
if [ $# -gt 1 ] || { [ -n "$redo" ] && [ $# -eq 0 ]; }; then
  usage >&2
  exit 2
fi
[ $# -eq 0 ] || check_set "$1"

table=$(scenarios) || exit 1
if [ -n "$list" ]; then
  while IFS=$'\t' read -r name count instruction; do
    printf '%-20s %-11s %s\n' "$name" "$([ "$count" = 0 ] && echo - || echo "$count read")" "$instruction"
  done <<<"$table"
  exit 0
fi
if [ -n "$redo" ] && ! cut -f1 <<<"$table" | grep -qxF -- "$redo"; then
  die "no scenario $redo in $scenarios_file"
fi

# pw-record treats --target as a hint and falls back to the default source, so check first.
nodes=$(pw-dump 2>/dev/null) || die "can't reach PipeWire to find the node $node"
jq -e --arg n "$node" 'any(.[]; .info.props["node.name"]? == $n)' <<<"$nodes" >/dev/null \
  || die "the node $node is absent (is the interface plugged in, on this host?); pick another with -n"

set=${1:-$(date +%F)}
dir=$state_dir/$set
info=$dir/set.info
mkdir -p "$dir"
format="$rate Hz, $sample_format, mono"
if [ -e "$info" ]; then
  recorded=$(sed -n 's/^node=//p' "$info")
  [ "$recorded" = "$node" ] || die "set $set was recorded from $recorded, not $node; start a new set"
else
  echo "New set $set in $dir." >&2
  read -r -p "Note what can't be recovered later (preamp gain position, mic, room): " note || note=""
  printf 'created=%s\nnode=%s\nformat=%s\nnote=%s\n' "$(date -Iseconds)" "$node" "$format" "$note" >"$info"
fi

# Records FILE from the node until Ctrl-C; fails, leaving no file, when nothing was captured.
record() {
  local part=$dir/.part.wav samples
  rm -f "$part"
  # Ctrl-C reaches pw-record, which closes the WAV; the trap keeps this script running past it.
  trap : INT
  pw-record --target "$node" --rate "$rate" --format "$sample_format" --channels 1 "$part" || true
  trap - INT
  samples=$(soxi -s "$part" 2>/dev/null || echo 0)
  if [ "${samples:-0}" -eq 0 ]; then
    rm -f "$part"
    echo "mic-scenarios: nothing recorded, take not kept" >&2
    return 1
  fi
  mv -f "$part" "$1"
}

total=$(grep -c . <<<"$table")
n=0 done=0
while IFS=$'\t' read -r name count instruction <&3; do
  n=$((n + 1))
  file=$dir/$name.wav
  if [ -n "$redo" ]; then
    [ "$name" = "$redo" ] || continue
  elif [ -e "$file" ]; then
    continue
  fi
  printf '\n[%d/%d] %s: %s\n' "$n" "$total" "$name" "$instruction" >&2
  [ "$count" = 0 ] || sentences "$count" | nl -w2 -s'  ' >&2
  read -r -p "Enter records (Ctrl-C ends the take), s skips, q quits: " answer || break
  case $answer in
    q) break ;;
    s) continue ;;
  esac
  record "$file" || continue
  if [ "$count" = 0 ]; then
    rm -f "$dir/$name.txt"
  else
    sentences "$count" >"$dir/$name.txt"
  fi
  printf 'take=%s %s\n' "$name" "$(date -Iseconds)" >>"$info"
  done=$((done + 1))
done 3<<<"$table"

missing=$(cut -f1 <<<"$table" | while read -r name; do [ -e "$dir/$name.wav" ] || echo "$name"; done | paste -sd' ')
echo "Recorded $done take(s) in $dir.${missing:+ Still missing: $missing (rerun mic-scenarios $set).}" >&2
echo "For voxtype-compare: mic-scenarios convert $set" >&2
