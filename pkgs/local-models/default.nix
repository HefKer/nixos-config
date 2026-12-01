{
  coreutils,
  curl,
  runCommandLocal,
  writeShellApplication,
  writeText,
  manifest ? writeText "local-models.tsv" "",
  modelsDir ? "/var/lib/local-models",
}:
let
  local-models = writeShellApplication {
    name = "local-models";
    runtimeInputs = [
      coreutils
      curl
    ];
    runtimeEnv = {
      LOCAL_MODELS_MANIFEST = manifest;
      LOCAL_MODELS_DIR = modelsDir;
    };
    text = builtins.readFile ./local-models.sh;
    passthru.tests = runCommandLocal "local-models-tests" {
      nativeBuildInputs = [ local-models ];
    } (builtins.readFile ./tests.sh);
  };
in
local-models
