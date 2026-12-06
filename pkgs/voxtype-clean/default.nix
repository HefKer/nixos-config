{ writers }:
writers.writePython3Bin "voxtype-clean" { } (builtins.readFile ./voxtype-clean.py)
