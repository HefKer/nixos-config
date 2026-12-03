{
  gh,
  lib,
  writers,
}:
writers.writePython3Bin "area-label" { flakeIgnore = [ "E501" ]; } (
  lib.replaceStrings [ "@gh@" ] [ (lib.getExe gh) ] (builtins.readFile ./area-label.py)
)
