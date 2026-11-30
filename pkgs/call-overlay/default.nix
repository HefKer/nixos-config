{ writers }:
writers.writePython3Bin "call-overlay" { } (builtins.readFile ./call_overlay.py)
