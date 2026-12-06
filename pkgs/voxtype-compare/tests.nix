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
  # Stands in for pw-record: writes a file bigger than a bare WAV header to its last argument.
  sample = callPackage ../voxtype-sample {
    pipewire = writeShellScriptBin "pw-record" ''
      for f; do :; done
      head -c 100 /dev/zero >"$f"
    '';
    sentences = writeText "sentences.txt" ''
      heard good

      Heard, parakeet!
      third one
    '';
  };
in
runCommandLocal "voxtype-compare-tests"
  {
    nativeBuildInputs = [
      compare
      sample
    ];
  }
  ''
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

    wer() { REF=$1 HYP=$2 awk -f ${./wer.awk}; }
    check_wer() {
      if [ "$(wer "$1" "$2")" != "$3" ]; then
        printf 'FAIL wer %s: "%s" vs "%s" gave %s\n' "$4" "$1" "$2" "$(wer "$1" "$2")"; fail=1
      fi
    }
    check_wer "the cat sat" "the cat sat" "0 3" "identical"
    check_wer "The cat, sat." "the  cat sat" "0 3" "case, punctuation, spacing"
    check_wer "don't stop" "dont stop" "0 2" "apostrophes"
    check_wer "the cat sat" "the dog sat" "1 3" "substitution"
    check_wer "the cat sat" "the big cat sat" "1 3" "insertion"
    check_wer "the cat sat on the mat" "the cat on the mat" "1 6" "deletion"
    check_wer "a b c d" "" "4 4" "nothing heard"

    # A sample without a .txt prints only its header, timing line and text.
    res=$(voxtype-compare -m good "$PWD/state/voxtype/samples/a.wav" | sed -E 's/wall +[0-9.]+s/wall Ns/')
    if [ "$res" != "$(printf '== %s\n%-22s wall Ns  transcribe 0.12s\n  heard good' "$PWD/state/voxtype/samples/a.wav" good)" ]; then
      printf 'FAIL: a sample without a reference prints\n%s\n' "$res"; fail=1
    fi

    rm state/voxtype/samples/*.wav
    if ! printf '\ns\n' | voxtype-sample -r take 2>/dev/null; then echo "FAIL: voxtype-sample -r"; fail=1; fi
    [ -s state/voxtype/samples/take-01.wav ] || { echo "FAIL: first sentence recorded"; fail=1; }
    [ "$(cat state/voxtype/samples/take-01.txt)" = "heard good" ] || { echo "FAIL: its reference"; fail=1; }
    [ ! -e state/voxtype/samples/take-02.wav ] || { echo "FAIL: s should skip"; fail=1; }
    [ ! -e state/voxtype/samples/take-03.wav ] || { echo "FAIL: stdin's end should stop"; fail=1; }
    echo old >state/voxtype/samples/take-01.txt
    printf '\n\n' | voxtype-sample -r take 2>/dev/null
    [ "$(cat state/voxtype/samples/take-01.txt)" = old ] || { echo "FAIL: rerun overwrote a sample"; fail=1; }
    [ "$(cat state/voxtype/samples/take-02.txt)" = "Heard, parakeet!" ] || { echo "FAIL: rerun records what is missing"; fail=1; }
    [ "$(cat state/voxtype/samples/take-03.txt)" = "third one" ] || { echo "FAIL: third sentence"; fail=1; }
    echo "heard good" >state/voxtype/samples/take-01.txt

    res=$(voxtype-compare -m good,parakeet)
    if ! grep -qE '^good +wall .*  WER 0\.0% \(0/2\)$' <<<"$res"; then echo "FAIL: WER of an exact match"; fail=1; fi
    expect "$res" "WER 50.0% (1/2)" "WER of a substitution"
    expect "$res" "WER 100.0% (2/2)" "WER of a miss"
    expect "$res" "== mean WER over 3 referenced sample(s)" "summary header"
    if ! grep -qE '^good +50\.0%$' <<<"$res"; then echo "FAIL: good's mean"; printf '%s\n' "$res"; fail=1; fi
    if ! grep -qE '^parakeet +50\.0%$' <<<"$res"; then echo "FAIL: parakeet's mean"; fail=1; fi
    res=$(voxtype-compare -m broken)
    if ! grep -qE '^broken +- +\(3 of 3 failed\)$' <<<"$res"; then echo "FAIL: a failing model's mean"; printf '%s\n' "$res"; fail=1; fi

    [ "$fail" = 0 ] && touch $out
  ''
