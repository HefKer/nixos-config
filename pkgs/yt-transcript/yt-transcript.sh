usage() {
  cat <<EOF
Usage: yt-transcript [options] VIDEO_ID_OR_URL
Print a YouTube video's transcript: its audio through Whisper on the GPU, or YouTube's
captions when the GPU is busy, Whisper fails or this host has no model (stderr says which).

  --prompt TERMS   names Whisper should spell right, comma separated, in place of the default:
                   $terms
  --whisper        Whisper even on a busy GPU, and fail rather than fall back
  --captions       YouTube's captions, without trying Whisper
  -o FILE          write to FILE instead of stdout
EOF
}

die() {
  echo "yt-transcript: $1" >&2
  exit 1
}

terms="Qwen, Nous, Ollama, llama.cpp, Hermes, MoE, prefill, Claude, Anthropic, GGUF, NixOS"
mode=auto out='' video=''
while (($#)); do
  case $1 in
    -h | --help)
      usage
      exit
      ;;
    --prompt | -o)
      (($# > 1)) || die "$1 needs a value"
      if [[ $1 == -o ]]; then out=$2; else terms=$2; fi
      shift
      ;;
    --whisper | --captions) mode=${1#--} ;;
    *)
      [[ -z $video ]] || die "one video at a time, got $video and $1"
      video=$1
      ;;
  esac
  shift
done
[[ -n $video ]] || {
  usage >&2
  exit 1
}

# A bare ID may start with '-', so an unknown option ends up here too.
[[ $video =~ (^|[?\&]v=|youtu\.be/|/(shorts|embed|live)/)([A-Za-z0-9_-]{11})($|[^A-Za-z0-9_-]) ]] \
  || die "not a YouTube video ID or URL: $video"
id=${BASH_REMATCH[3]}

tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

# Mean load over a second on the busiest card; drivers without gpu_busy_percent never count as busy.
gpu_busy() {
  local file load sum max=0
  for file in "${YT_TRANSCRIPT_DRM:-/sys/class/drm}"/card*/device/gpu_busy_percent; do
    [[ -r $file ]] || continue
    sum=0
    for _ in 1 2 3 4 5; do
      load=$(<"$file") || load=0
      sum=$((sum + load))
      sleep 0.2
    done
    ((sum / 5 > max)) && max=$((sum / 5))
  done
  ((max >= 50))
}

whisper() {
  local lang
  echo "yt-transcript: downloading the audio of $id" >&2
  # --ignore-config: the user's own format and metadata options are for watching videos.
  lang=$(yt-dlp --ignore-config -q --no-warnings --no-playlist --no-simulate -x --audio-format flac \
    --postprocessor-args "ExtractAudio:-ar 16000 -ac 1" --print language \
    -o "$tmp/audio.%(ext)s" "https://www.youtube.com/watch?v=$id") || return 1
  # The uploader's language, since Whisper guesses from the first 30 s, which may be music.
  lang=${lang%%-*}
  [[ $lang =~ ^[a-z]{2,3}$ ]] || lang=auto
  echo "yt-transcript: transcribing" >&2
  # As a bare list the terms don't stick ("Quen"); as a glossary, carried into every window, they do.
  whisper-cli -m "$YT_TRANSCRIPT_MODEL" -l "$lang" -nt --prompt "Glossary: $terms." \
    --carry-initial-prompt "$tmp/audio.flac" >"$tmp/raw" 2>"$tmp/log" || {
    tail -n 5 "$tmp/log" >&2
    return 1
  }
  # A video without speech gives blank lines.
  [[ $(<"$tmp/raw") == *[![:space:]]* ]] || {
    echo "yt-transcript: Whisper heard nothing" >&2
    return 1
  }
}

captions() {
  # Its argparse takes an ID starting with '-' only after --.
  youtube_transcript_api --format json -- "$id" >"$tmp/captions" || return 1
  jq -er '.[][].text' "$tmp/captions" >"$tmp/raw" 2>/dev/null || {
    cat "$tmp/captions" >&2
    return 1
  }
}

if [[ $mode == auto ]]; then
  if [[ -z $YT_TRANSCRIPT_MODEL ]]; then
    echo "yt-transcript: no Whisper model on this host, using YouTube's captions" >&2
    mode=captions
  elif gpu_busy; then
    echo "yt-transcript: the GPU is busy, using YouTube's captions (--whisper to insist)" >&2
    mode=captions
  fi
fi

case $mode in
  captions) captions || die "no captions for $id" ;;
  whisper)
    [[ -n $YT_TRANSCRIPT_MODEL ]] || die "no Whisper model on this host"
    whisper || die "transcribing $id failed"
    ;;
  auto)
    whisper || {
      echo "yt-transcript: Whisper failed, using YouTube's captions" >&2
      captions || die "no captions for $id either"
    }
    ;;
esac

# Wrapped, since an agent's file reader cuts off a very long line.
tr -s '[:space:]' ' ' <"$tmp/raw" | sed 's/^ //' | fmt -w 100 >"$tmp/text"
[[ -s $tmp/text ]] || die "the transcript of $id is empty"
if [[ -n $out ]]; then cat "$tmp/text" >"$out"; else cat "$tmp/text"; fi
