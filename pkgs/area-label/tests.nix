{
  callPackage,
  python3,
  runCommandLocal,
  writeShellScriptBin,
  writeText,
}:
let
  # Lists $FAKE/issues.json; logs each edit.
  fakeGh = writeShellScriptBin "gh" ''
    case "$1 $2" in
      "issue list") cat "$FAKE/issues.json" ;;
      "issue edit") shift 2; echo "edit $*" >>"$FAKE/log" ;;
      *) echo "fake gh: unexpected $*" >&2; exit 1 ;;
    esac
  '';
  area-label = callPackage ./. { gh = fakeGh; };

  # Answers 0.9 for areas named in the issue title, 0.1 otherwise; logs each title it is sent.
  fakeJev = writeText "jev" ''
    import json, sys
    request = json.load(sys.stdin)
    title = request["state"]["issue"]["title"]
    with open(sys.argv[0] + ".log", "a") as log:
        log.write(title + "\n")
    if "jev-down" in title:
        sys.exit(2)
    print(json.dumps({"answers": {name: {"type": "noul", "noul": 0.9 if name in title.split() else 0.1}
                                  for name in request["questions"]}}))
  '';

  issues = writeText "issues.json" (
    builtins.toJSON [
      {
        number = 1;
        title = "nvim dots table copy bug";
        body = "";
        labels = [ ];
      }
      {
        number = 2;
        title = "audio hardware buds drop";
        body = null;
        labels = [ { name = "needs-triage"; } ];
      }
      {
        number = 3;
        title = "Privacy: email in commits";
        body = "";
        labels = [ ];
      }
      {
        number = 4;
        title = "memes already labelled";
        body = "";
        labels = [ { name = "memes"; } ];
      }
      {
        number = 5;
        title = "read-later stack";
        body = "";
        labels = [ ];
      }
      {
        number = 6;
        title = "jev-down phone";
        body = "";
        labels = [ ];
      }
    ]
  );
in
runCommandLocal "area-label-tests" { nativeBuildInputs = [ python3 ]; } ''
  export FAKE=$PWD/fake HOME=$PWD/home XDG_STATE_HOME=$PWD/state AREA_LABEL_JEV=$PWD/jev
  mkdir -p "$FAKE" "$HOME"
  cp ${issues} "$FAKE/issues.json"
  cp ${fakeJev} jev
  fail() { echo "FAIL: $*"; exit 1; }

  # A failed Jev call is an error, not a "no area fits", and isn't recorded.
  rc=0; ${area-label}/bin/area-label >out 2>err || rc=$?
  [ "$rc" = 1 ] || fail "exit $rc, want 1"
  grep -q 'jev failed on #6' err || fail "no error for #6"

  # dots gives way to nvim; several areas stack; a title about privacy never reaches Jev.
  grep -qx 'edit 1 --repo HefKer/nixos-issues --add-label nvim' "$FAKE/log" || fail "#1: $(cat "$FAKE/log")"
  grep -qx 'edit 2 --repo HefKer/nixos-issues --add-label audio,hardware' "$FAKE/log" || fail "#2"
  grep -q '#3 kept off TypeSafe' out || fail "#3 not kept off"
  grep -q Privacy jev.log && fail "#3 sent to Jev"
  grep -q 'memes already' jev.log && fail "#4 has an area label but was asked"
  grep -q '#5 no area fits' out || fail "#5"
  grep -q '^edit 5' "$FAKE/log" && fail "#5 edited with no label"

  # A second run asks only about what wasn't answered: #6, which fails again.
  : >jev.log; : >"$FAKE/log"
  ${area-label}/bin/area-label >out 2>err || true
  [ "$(sort -u jev.log)" = "jev-down phone" ] || fail "rerun asked: $(cat jev.log)"
  [ -s "$FAKE/log" ] && fail "rerun edited: $(cat "$FAKE/log")"

  # A dry run edits and records nothing.
  rm -r state; : >"$FAKE/log"
  ${area-label}/bin/area-label --dry-run >out 2>err || true
  [ -s "$FAKE/log" ] && fail "dry run edited"
  [ -e state ] && fail "dry run recorded"
  grep -q '#1 +nvim' out || fail "dry run output: $(cat out)"

  touch $out
''
