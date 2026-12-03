{
  lib,
  stdenvNoCC,
  makeWrapper,
  python3,
  libnotify,
  niri,
  callPackage,
  # The dotfiles' scripts dir, for claude-prompt-tab and the claude-prompt it runs.
  scripts,
}:
# herdr, wezterm and qutebrowser come from PATH: going asks the running ones.
stdenvNoCC.mkDerivation {
  pname = "go-palette";
  version = "0.1.0";
  src = ./.;
  nativeBuildInputs = [ makeWrapper ];
  doCheck = true;
  nativeCheckInputs = [ python3 ];
  checkPhase = ''
    runHook preCheck
    HOME=$TMPDIR PYTHONPATH=. python3 -m unittest tests/test_go_palette.py
    runHook postCheck
  '';
  installPhase = ''
    install -Dm644 -t $out/share/go-palette/go_palette go_palette/*.py
    makeWrapper ${lib.getExe python3} $out/bin/go-palette \
      --add-flags "-m go_palette" \
      --prefix PYTHONPATH : $out/share/go-palette \
      --set GO_PALETTE_SCRIPTS ${lib.escapeShellArg scripts} \
      --prefix PATH : ${
        lib.makeBinPath [
          libnotify
          niri
          (callPackage ../repeat { })
          (callPackage ../summon { })
        ]
      }
  '';
  meta.mainProgram = "go-palette";
}
