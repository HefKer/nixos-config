{
  lib,
  stdenvNoCC,
  makeWrapper,
  python3,
  dms,
  pipewire,
}:
stdenvNoCC.mkDerivation {
  pname = "muted-talk";
  version = "0.1.0";
  src = ./.;
  nativeBuildInputs = [ makeWrapper ];
  doCheck = true;
  nativeCheckInputs = [ python3 ];
  checkPhase = ''
    runHook preCheck
    python3 test.py muted-talk.py
    runHook postCheck
  '';
  installPhase = ''
    install -Dm644 muted-talk.py $out/share/muted-talk/muted-talk.py
    makeWrapper ${lib.getExe python3} $out/bin/muted-talk \
      --add-flags $out/share/muted-talk/muted-talk.py \
      --prefix PATH : ${
        lib.makeBinPath [
          dms
          pipewire
        ]
      }
  '';
  meta.mainProgram = "muted-talk";
}
