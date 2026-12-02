{
  callPackage,
  coreutils,
  gawk,
  gnugrep,
  gnused,
  lib,
  linkFarm,
  voxtype,
  writeShellApplication,
  writeText,
  models ? callPackage ../voxtype-models.nix { },
  whisperVoxtype ? voxtype.override { vulkanSupport = true; },
  parakeetVoxtype ? voxtype.override { onnxSupport = true; },
  # Each entry: the name voxtype takes, the voxtype build that runs it, and its file in the models dir.
  entries ? [
    {
      name = "small.en";
      bin = whisperVoxtype;
      file = "ggml-small.en.bin";
    }
    {
      name = "medium.en";
      bin = whisperVoxtype;
      file = "ggml-medium.en.bin";
    }
    {
      name = "large-v3-turbo";
      bin = whisperVoxtype;
      file = "ggml-large-v3-turbo.bin";
    }
    {
      name = "parakeet-tdt-0.6b-v3";
      bin = parakeetVoxtype;
      file = "parakeet-tdt-0.6b-v3";
    }
  ],
}:
let
  table = writeText "voxtype-compare-models.tsv" (
    lib.concatMapStrings (e: "${e.name}\t${lib.getExe e.bin}\n") entries
  );
  data = linkFarm "voxtype-compare-data" (
    map (e: {
      name = "voxtype/models/${e.file}";
      path = models.${e.name};
    }) entries
  );
  voxtype-compare = writeShellApplication {
    name = "voxtype-compare";
    runtimeInputs = [
      coreutils
      gawk
      gnugrep
      gnused
    ];
    runtimeEnv = {
      VOXTYPE_COMPARE_MODELS = table;
      VOXTYPE_COMPARE_DATA = data;
    };
    text = builtins.readFile ./voxtype-compare.sh;
  };
in
voxtype-compare
