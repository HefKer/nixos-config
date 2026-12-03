{
  callPackage,
  runCommandLocal,
  writeShellScriptBin,
  writeText,
}:
let
  # Mimics voxtype transcribe: log lines (one coloured) on stdout, then a blank line and the text.
  fake = writeShellScriptBin "voxtype" ''
    [ "$1" = --model ] && [ "$3" = transcribe ] || exit 64
    [ -e "$XDG_DATA_HOME/voxtype/models/$2.bin" ] || { echo "model $2 not found" >&2; exit 1; }
    [ "$2" = broken ] && { echo "Error: boom" >&2; exit 1; }
    echo "Loading audio file: \"$4\""
    if [ "$2" = parakeet ]; then
      echo "2026 INFO Parakeet Tdt transcription completed in 0.34s: \"heard...\""
    else
      printf '\e[2m2026\e[0m \e[32m INFO\e[0m Transcription completed in 0.12s: "heard..."\n'
    fi
    printf '\nheard %s\n' "$2"
  '';
  compare = callPackage ./. {
    models = {
      good = writeText "good.bin" "";
      broken = writeText "broken.bin" "";
      parakeet = writeText "parakeet.bin" "";
    };
    entries = [
      {
        name = "good";
        bin = fake;
        file = "good.bin";
      }
      {
        name = "parakeet";
        bin = fake;
        file = "parakeet.bin";
      }
      {
        name = "broken";
        bin = fake;
        file = "broken.bin";
      }
    ];
  };
in
runCommandLocal "voxtype-compare-tests" { nativeBuildInputs = [ compare ]; } ''
  export HOME=$PWD/home XDG_STATE_HOME=$PWD/state
  mkdir -p "$HOME"
  fail=0
  expect() {
    if ! grep -qF -- "$2" <<<"$1"; then
      printf 'FAIL %s: no %s in\n%s\n' "$3" "$2" "$1"
      fail=1
    fi
  }

  if res=$(voxtype-compare 2>&1); then
    echo "FAIL: no samples should exit non-zero"; fail=1
  fi
  expect "$res" "record one with voxtype-sample" "no samples"

  mkdir -p state/voxtype/samples
  touch state/voxtype/samples/a.wav state/voxtype/samples/b.wav
  res=$(voxtype-compare)
  expect "$res" "== $PWD/state/voxtype/samples/a.wav" "first sample"
  expect "$res" "== $PWD/state/voxtype/samples/b.wav" "second sample"
  expect "$res" "transcribe 0.12s" "voxtype's own time, colour stripped"
  expect "$res" "  heard good" "text after the blank line"
  expect "$res" "transcribe 0.34s" "Parakeet's lower-case time line"
  if ! grep -qE '^broken +failed:' <<<"$res"; then echo "FAIL: a failing model"; fail=1; fi
  expect "$res" "  Error: boom" "its error"
  if grep -q "Loading audio" <<<"$res"; then echo "FAIL: log lines leak into the text"; fail=1; fi
  if ! grep -qE '^good +wall +[0-9]+\.[0-9]{2}s' <<<"$res"; then echo "FAIL: wall time"; fail=1; fi

  res=$(voxtype-compare -m broken "$PWD/state/voxtype/samples/a.wav")
  if grep -q "heard good" <<<"$res"; then echo "FAIL: -m should skip other models"; fail=1; fi
  if [ "$(grep -c '^==' <<<"$res")" != 1 ]; then echo "FAIL: explicit sample only"; fail=1; fi

  if voxtype-compare -m nope >/dev/null 2>&1; then echo "FAIL: unknown -m model should fail"; fail=1; fi

  [ "$fail" = 0 ] && touch $out
''
