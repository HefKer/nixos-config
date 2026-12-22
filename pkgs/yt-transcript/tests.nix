{
  callPackage,
  runCommandLocal,
  writeShellScriptBin,
  writeText,
}:
let
  # Writes the audio file its -o template names and prints the language, as --print language does.
  yt-dlp = writeShellScriptBin "yt-dlp" ''
    [ -z "$FAIL_DOWNLOAD" ] || exit 1
    for f; do
      [ "$prev" = -o ] && touch "''${f/%"%(ext)s"/flac}"
      prev=$f
    done
    echo "''${VIDEO_LANG-en-US}"
  '';
  whisper-cpp-vulkan = writeShellScriptBin "whisper-cli" ''
    [ -z "$FAIL_WHISPER" ] || { echo "whisper: boom" >&2; exit 1; }
    for f; do :; done
    [ -e "$f" ] || exit 1
    echo "$@" >"$ARGS"
    [ -z "$SILENT" ] || { printf '\n \n'; exit 0; }
    printf '\n whisper heard\n this\n'
  '';
  youtube-transcript-api = writeShellScriptBin "youtube_transcript_api" ''
    [ "$3" = -- ] || exit 64
    [ -z "$FAIL_CAPTIONS" ] || { echo "Could not retrieve a transcript"; exit 0; }
    printf '[[{"text":"captions of"},{"text":"%s"}]]' "$4"
  '';
  build =
    model:
    callPackage ./. {
      inherit
        model
        yt-dlp
        whisper-cpp-vulkan
        youtube-transcript-api
        ;
    };
in
runCommandLocal "yt-transcript-tests"
  {
    nativeBuildInputs = [ (build (writeText "model.bin" "")) ];
    captionsOnly = build null;
  }
  ''
    export ARGS=$PWD/args YT_TRANSCRIPT_DRM=$PWD/drm
    mkdir -p drm/card0/device
    echo 3 >drm/card0/device/gpu_busy_percent
    id=dQw4w9WgXcQ
    fail=0
    # expect WANT WHAT CMD...: CMD succeeds and prints exactly WANT.
    expect() {
      want=$1 what=$2
      shift 2
      got=$("$@" 2>err) && [ "$got" = "$want" ] || { echo "FAIL: $what: got '$got'"; cat err; fail=1; }
    }
    refuse() {
      what=$1
      shift
      if "$@" >/dev/null 2>&1; then echo "FAIL: $what exits 0"; fail=1; fi
    }
    args() {
      grep -qF -- "$1" args || { echo "FAIL: whisper-cli ran without '$1': $(cat args)"; fail=1; }
    }

    expect "whisper heard this" "a bare ID" yt-transcript $id
    args "-l en "
    args "Glossary: Qwen, Nous"
    for url in "https://www.youtube.com/watch?v=$id&t=3" "https://youtu.be/$id?si=x" "https://youtube.com/shorts/$id"; do
      expect "captions of $id" "$url" yt-transcript --captions "$url"
    done
    expect "captions of -Qw4w9WgXcQ" "an ID starting with a dash" yt-transcript --captions -Qw4w9WgXcQ

    expect "whisper heard this" "--prompt" yt-transcript $id --prompt "Foo, Bar"
    args "Glossary: Foo, Bar."
    VIDEO_LANG=NA expect "whisper heard this" "an unknown language" yt-transcript $id
    args "-l auto "

    expect "" "-o prints nothing" yt-transcript -o file $id
    [ "$(cat file)" = "whisper heard this" ] || { echo "FAIL: -o wrote '$(cat file)'"; fail=1; }

    FAIL_WHISPER=1 expect "captions of $id" "a failing Whisper" yt-transcript $id
    FAIL_DOWNLOAD=1 expect "captions of $id" "a failing download" yt-transcript $id
    SILENT=1 expect "captions of $id" "Whisper hearing nothing" yt-transcript $id
    FAIL_WHISPER=1 refuse "--whisper with a failing Whisper" yt-transcript --whisper $id
    FAIL_CAPTIONS=1 refuse "a video without captions" yt-transcript --captions $id

    echo 97 >drm/card0/device/gpu_busy_percent
    expect "captions of $id" "a busy GPU" yt-transcript $id
    expect "whisper heard this" "--whisper on a busy GPU" yt-transcript --whisper $id

    expect "captions of $id" "a host without a model" "$captionsOnly/bin/yt-transcript" $id
    refuse "--whisper without a model" "$captionsOnly/bin/yt-transcript" --whisper $id

    refuse "no video" yt-transcript
    refuse "an unknown option" yt-transcript --bogus
    refuse "two videos" yt-transcript $id $id
    refuse "--prompt without a value" yt-transcript $id --prompt

    [ $fail = 0 ] && touch "$out"
    exit $fail
  ''
