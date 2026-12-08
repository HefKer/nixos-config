{
  lib,
  writers,
  wl-clipboard,
  dms,
}:
writers.writePython3Bin "voxtype-clean" { } (
  builtins.replaceStrings
    [ "@wl_copy@" "@dms@" ]
    [ (lib.getExe' wl-clipboard "wl-copy") "${dms}/bin/dms" ]
    (builtins.readFile ./voxtype-clean.py)
)
