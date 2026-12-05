{
  lib,
  stdenvNoCC,
  makeWrapper,
  python3,
  bash,
  dms,
  voxtype,
  voxtype-dictate,
}:
stdenvNoCC.mkDerivation {
  pname = "voxtype-command";
  version = "0.1.0";
  src = ./.;
  nativeBuildInputs = [ makeWrapper ];
  doCheck = true;
  nativeCheckInputs = [ python3 ];
  checkPhase = ''
    runHook preCheck
    python3 test.py voxtype-command.py
    runHook postCheck
  '';
  installPhase = ''
    install -Dm644 voxtype-command.py $out/share/voxtype-command/voxtype-command.py
    makeWrapper ${lib.getExe python3} $out/bin/voxtype-command \
      --add-flags $out/share/voxtype-command/voxtype-command.py \
      --prefix PATH : ${
        lib.makeBinPath [
          bash
          dms
          voxtype
          voxtype-dictate
        ]
      }
  '';
  meta.mainProgram = "voxtype-command";
}
