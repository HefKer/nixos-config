{
  lib,
  writers,
  wl-clipboard,
  wezterm,
  dms,
}:
writers.writePython3Bin "voxtype-clean" { } (
  builtins.replaceStrings
    [
      "@wl_copy@"
      "@dms@"
      "@wezterm@"
    ]
    [
      (lib.getExe' wl-clipboard "wl-copy")
      "${dms}/bin/dms"
      (lib.getExe wezterm)
    ]
    (builtins.readFile ./voxtype-clean.py)
)
