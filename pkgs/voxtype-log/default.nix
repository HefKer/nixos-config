{ writers }:
writers.writePython3Bin "voxtype-log" { } (builtins.readFile ./voxtype-log.py)
