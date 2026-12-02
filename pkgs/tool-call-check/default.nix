{
  lib,
  stdenvNoCC,
  makeWrapper,
  python3,
  port,
  models,
}:
stdenvNoCC.mkDerivation {
  pname = "tool-call-check";
  version = "0.1.0";
  src = ./.;
  nativeBuildInputs = [ makeWrapper ];
  doCheck = true;
  nativeCheckInputs = [ python3 ];
  checkPhase = ''
    runHook preCheck
    python3 test.py tool-call-check.py turns.json
    runHook postCheck
  '';
  installPhase = ''
    install -Dm644 tool-call-check.py $out/share/tool-call-check/tool-call-check.py
    install -Dm644 turns.json $out/share/tool-call-check/turns.json
    makeWrapper ${lib.getExe python3} $out/bin/tool-call-check \
      --add-flags $out/share/tool-call-check/tool-call-check.py \
      --set TOOL_CALL_CHECK_URL http://127.0.0.1:${toString port} \
      --set TOOL_CALL_CHECK_TURNS $out/share/tool-call-check/turns.json \
      --set TOOL_CALL_CHECK_MODELS ${lib.escapeShellArg (lib.concatStringsSep " " models)}
  '';
  meta.mainProgram = "tool-call-check";
}
