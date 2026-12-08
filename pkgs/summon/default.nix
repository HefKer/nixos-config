{
  jq,
  libnotify,
  runCommandLocal,
  writeShellApplication,
  writeShellScriptBin,
}:
let
  # notify-send is a parameter, so the tests can swap in one that logs.
  mkSummon =
    notify:
    writeShellApplication {
      name = "summon";
      runtimeInputs = [
        jq
        notify
      ];
      text = builtins.readFile ./summon.sh;
    };

  summon = (mkSummon libnotify).overrideAttrs (_: {
    passthru.tests = runCommandLocal "summon-tests" {
      nativeBuildInputs = [
        (mkSummon fakeNotify)
        fakeNiri
        jq
      ];
    } (builtins.readFile ./tests.sh);
  });

  # Logs each toast beside the actions.
  fakeNotify = writeShellScriptBin "notify-send" ''
    echo "notify $*" >>"$LOG"
  '';

  # Serves $WINDOWS as the window list and logs each action, so the tests need no compositor.
  fakeNiri = writeShellScriptBin "niri" ''
    if [ "$2" = --json ]; then cat "$WINDOWS"; else shift; echo "$*" >>"$LOG"; fi
  '';
in
summon
