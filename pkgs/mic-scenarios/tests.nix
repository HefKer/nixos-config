{
  callPackage,
  runCommandLocal,
  sox,
  writeShellScriptBin,
  symlinkJoin,
  writeText,
}:
let
  # Fake PipeWire: pw-dump lists $FAKE_NODES; pw-record logs its args and writes 0.1 s of tone, or a bare header under $FAKE_EMPTY.
  pipewire = symlinkJoin {
    name = "fake-pipewire";
    paths = [
      (writeShellScriptBin "pw-dump" ''
        printf '['; sep=""
        for n in $FAKE_NODES; do printf '%s{"info":{"props":{"node.name":"%s"}}}' "$sep" "$n"; sep=,; done
        printf ',{"info":{}}]\n'
      '')
      (writeShellScriptBin "pw-record" ''
        echo "$*" >>"$PW_LOG"
        for f; do :; done
        if [ -n "''${FAKE_EMPTY-}" ]; then
          # By hand, since sox 14.8.1 writes a bogus length for an empty file: 48 kHz f32 mono, 0 bytes of data.
          printf 'RIFF\x24\0\0\0WAVEfmt \x10\0\0\0\x03\0\x01\0\x80\xbb\0\0\0\xee\x02\0\x04\0\x20\0data\0\0\0\0' >"$f"
        else
          ${sox}/bin/sox -n -r 48000 -e floating-point -b 32 -c 1 "$f" synth 0.1 sine 440
        fi
      '')
    ];
  };
  sentences = writeText "sentences.txt" ''
    one two

    three four
    five six
  '';
  scenarios = writeText "scenarios.txt" ''
    # comment
    room   -      Nobody speaks.

    read-all read  Read everything.
    read-two read:2  Read two.
  '';
  mic = callPackage ./. {
    inherit pipewire sentences scenarios;
    node = "the-m2";
  };
  real = callPackage ./. {
    inherit pipewire;
    node = "the-m2";
  };
in
runCommandLocal "mic-scenarios-tests"
  {
    nativeBuildInputs = [
      mic
      sox
    ];
  }
  ''
    export HOME=$PWD/home XDG_STATE_HOME=$PWD/state PW_LOG=$PWD/pw.log FAKE_NODES="other the-m2"
    mkdir -p "$HOME"
    touch "$PW_LOG"
    fail=0
    no() { echo "FAIL: $*"; fail=1; }
    expect() { grep -qF -- "$2" <<<"$1" || { printf 'FAIL %s: no %s in\n%s\n' "$3" "$2" "$1"; fail=1; }; }
    set_dir=state/mic-scenarios/s1

    # The committed list parses.
    res=$(${real}/bin/mic-scenarios -l) || no "the committed scenarios.txt fails to parse"
    expect "$res" "read-normal" "committed list"

    res=$(mic-scenarios -h)
    expect "$res" "${scenarios}" "usage names the scenarios file"
    expect "$res" "$PWD/state/mic-scenarios/SET/" "usage names the output location"

    res=$(mic-scenarios -l)
    expect "$res" "read-two             2 read" "read:N parsed"
    expect "$res" "read-all             3 read" "read counts sentences, not blank lines"

    bad() {
      printf '%s\n' "$1" >bad.txt
      if res=$(mic-scenarios -f bad.txt -l 2>&1); then no "$2 should fail"; fi
      expect "$res" "bad.txt:$3:" "$2 names its line"
    }
    bad $'a - x\na - y' "a duplicate name" 2
    bad 'a/b - x' "a name with a slash" 1
    bad 'a loud x' "an unknown kind" 1
    bad 'a read:4 x' "read:N past the sentences" 1
    bad 'a -' "no instruction" 1
    printf '# only a comment\n' >empty.txt
    if res=$(mic-scenarios -f empty.txt -l 2>&1); then no "an empty list should fail"; fi
    expect "$res" "no scenarios in empty.txt" "empty list message"
    if mic-scenarios convert .. 2>/dev/null; then no "convert .. should fail"; fi

    if res=$(FAKE_NODES=other mic-scenarios s1 </dev/null 2>&1); then no "an absent node should fail"; fi
    expect "$res" "the node the-m2 is absent" "absent node message"
    [ ! -e state/mic-scenarios/s1 ] || no "an absent node made the set"
    if res=$(mic-scenarios -n nope s1 </dev/null 2>&1); then no "an absent -n node should fail"; fi
    expect "$res" "nope is absent" "-n node message"

    # Note, record room, skip read-all, record read-two.
    printf 'gain at 2 o clock\n\ns\n\n' | mic-scenarios s1 2>/dev/null || no "first run"
    [ "$(soxi -r $set_dir/room.wav)" = 48000 ] || no "48 kHz"
    [ "$(soxi -c $set_dir/room.wav)" = 1 ] || no "mono"
    soxi -e $set_dir/room.wav | grep -q "Floating Point" || no "float"
    [ ! -e $set_dir/room.txt ] || no "room has no reference"
    [ ! -e $set_dir/read-all.wav ] || no "s skips"
    [ "$(cat $set_dir/read-two.txt)" = $'one two\nthree four' ] || no "read-two's reference"
    expect "$(cat $set_dir/set.info)" "node=the-m2" "metadata node"
    expect "$(cat $set_dir/set.info)" "format=48000 Hz, f32, mono" "metadata format"
    expect "$(cat $set_dir/set.info)" "note=gain at 2 o clock" "metadata note"
    grep -q '^created=' $set_dir/set.info || no "metadata date"
    expect "$(cat "$PW_LOG")" "--target the-m2 --rate 48000 --format f32 --channels 1" "pw-record arguments"
    [ -z "$(ls -A $set_dir | grep part)" ] || no "a partial file left behind"

    # Rerun: only read-all is missing; no note asked.
    cp $set_dir/room.wav room.before
    : >"$PW_LOG"
    res=$(printf '\n' | mic-scenarios s1 2>&1) || no "rerun"
    [ "$(wc -l <"$PW_LOG")" = 1 ] || no "rerun recorded more than the missing one"
    cmp -s room.before $set_dir/room.wav || no "rerun touched a finished take"
    [ "$(cat $set_dir/read-all.txt)" = $'one two\nthree four\nfive six' ] || no "read-all's reference"
    [ "$(grep -c '^note=' $set_dir/set.info)" = 1 ] || no "rerun asked for the note again"
    if grep -q "Still missing" <<<"$res"; then no "nothing should be missing"; fi

    # Redo one by name: replaces only it.
    cp $set_dir/read-two.wav two.before
    touch -d 2000-01-01 $set_dir/read-two.wav $set_dir/room.wav $set_dir/read-all.wav
    : >"$PW_LOG"
    printf '\n' | mic-scenarios -r read-two s1 2>/dev/null || no "redo"
    [ "$(wc -l <"$PW_LOG")" = 1 ] || no "redo recorded more than one"
    [ "$(stat -c %Y $set_dir/read-two.wav)" -gt 946771200 ] || no "redo replaced its take"
    [ "$(stat -c %Y $set_dir/room.wav)" -le 946771200 ] || no "redo touched another take"
    if mic-scenarios -r nope s1 </dev/null 2>/dev/null; then no "redo of an unknown scenario should fail"; fi
    if mic-scenarios -r room </dev/null 2>/dev/null; then no "redo without a set should fail"; fi

    # An empty take is reported and not kept, and the old take survives.
    res=$(printf '\n' | FAKE_EMPTY=1 mic-scenarios -r read-two s1 2>&1)
    expect "$res" "nothing recorded" "empty take reported"
    [ -e $set_dir/read-two.wav ] || no "an empty redo removed the old take"
    rm $set_dir/room.wav
    res=$(printf '\n' | FAKE_EMPTY=1 mic-scenarios s1 2>&1)
    [ ! -e $set_dir/room.wav ] || no "an empty take was kept"
    expect "$res" "Still missing: room" "missing scenario reported"

    # A set records one node.
    if res=$(mic-scenarios -n other s1 </dev/null 2>&1); then no "another node on an existing set should fail"; fi
    expect "$res" "recorded from the-m2" "node mismatch message"

    # convert: 16 kHz mono s16 copies beside their references.
    mic-scenarios convert s1 2>/dev/null || no "convert"
    [ "$(soxi -r $set_dir/16k/read-two.wav)" = 16000 ] || no "converted to 16 kHz"
    [ "$(soxi -b $set_dir/16k/read-two.wav)" = 16 ] || no "converted to 16 bit"
    soxi -e $set_dir/16k/read-two.wav | grep -q "Signed Integer" || no "converted to signed"
    cmp -s $set_dir/read-two.txt $set_dir/16k/read-two.txt || no "reference copied"
    [ ! -e $set_dir/16k/room.wav ] || no "convert invented a take"
    touch $set_dir/16k/gone.wav
    mic-scenarios convert s1 2>/dev/null || no "convert again"
    [ ! -e $set_dir/16k/gone.wav ] || no "convert kept a stale copy"
    if mic-scenarios convert nope 2>/dev/null; then no "convert of a missing set should fail"; fi

    [ "$fail" = 0 ] && touch $out
  ''
