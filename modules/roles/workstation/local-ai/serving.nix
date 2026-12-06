{
  config,
  lib,
  pkgs,
  consts,
  ...
}:
let
  cfg = config.custom.roles.workstation.local-ai;

  # Vulkan over ROCm: 17-34% faster generation on every model, same tool calls; ROCm won only the coder's prompt processing (HefKer/nixos-issues#264).
  llama-server = lib.getExe' pkgs.llama-cpp-vulkan "llama-server";

  # GGUFs are 1-20 GB each, so they stay out of the store; local-models fetches them here.
  modelsDir = "/var/lib/local-models";
  port = 11435;

  models = {
    coder = {
      repo = "unsloth/Qwen3.6-35B-A3B-GGUF";
      file = "Qwen3.6-35B-A3B-UD-Q4_K_M.gguf";
      sha256 = "ac0e2c1189e055faa36eff361580e79c5bd6f8e76bffb4ce547f167d53e31a61";
      # The file is larger than VRAM: the first 30 layers' experts stay in RAM, which costs no speed over 24.
      args = "--jinja -c 32768 -ngl 99 --n-cpu-moe 30";
      group = "large";
      ttl = 900;
    };
    gpt-oss-20b = {
      repo = "unsloth/gpt-oss-20b-GGUF";
      file = "gpt-oss-20b-Q4_K_M.gguf";
      sha256 = "c27536640e410032865dc68781d80a08b98f8db5e93575919af8ccc0568aeb4f";
      # Fills VRAM beside utility, about 1 GiB spilling to GTT; makes only the first of several parallel calls (3 of 20 tool-call turns wrong).
      args = "--jinja -c 32768 -ngl 99";
      group = "large";
      ttl = 900;
    };
    utility = {
      repo = "unsloth/Qwen3.5-4B-GGUF";
      file = "Qwen3.5-4B-Q4_K_M.gguf";
      sha256 = "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4";
      # Each dictation is a fresh prompt, so the host-RAM prompt cache (8 GiB by default) only grows; 512 MiB caps it.
      args = "--jinja -c 16384 -ngl 99 --reasoning-budget 0 --cache-ram 512";
      group = "small";
    };
    embed = {
      repo = "Qwen/Qwen3-Embedding-0.6B-GGUF";
      file = "Qwen3-Embedding-0.6B-Q8_0.gguf";
      sha256 = "06507c7b42688469c4e7298b0a1e16deff06caf291cf0a5b278c308249c3e439";
      # On the CPU, so it takes no VRAM from the models above.
      args = "--embedding --pooling last -c 8192 -ngl 0";
      group = "small";
    };
  };

  chatModels = lib.attrNames (lib.filterAttrs (_: m: !lib.hasInfix "--embedding" m.args) models);

  members = group: lib.attrNames (lib.filterAttrs (_: m: m.group == group) models);

  manifest = pkgs.writeText "local-models.tsv" (
    lib.concatStrings (lib.mapAttrsToList (_: m: "${m.repo}\t${m.file}\t${m.sha256}\n") models)
  );
in
{
  config = lib.mkIf cfg.enable {
    services.llama-swap = {
      enable = true;
      inherit port;
      settings = {
        # A cold 20 GB load from disk outlasts the default.
        healthCheckTimeout = 300;
        models = lib.mapAttrs (
          _: m:
          {
            cmd = "${llama-server} --port \${PORT} --no-webui -m ${modelsDir}/${m.file} ${m.args}";
          }
          // lib.optionalAttrs (m ? ttl) { inherit (m) ttl; }
        ) models;
        groups = {
          # One large model at a time; loading one leaves the small group alone.
          large = {
            swap = true;
            exclusive = false;
            members = members "large";
          };
          # Stay loaded whichever large model is in.
          small = {
            swap = false;
            exclusive = false;
            persistent = true;
            members = members "small";
          };
        };
      };
    };

    systemd.tmpfiles.rules = [ "d ${modelsDir} 0755 ${consts.username} users -" ];

    environment.systemPackages = [
      (pkgs.callPackage ../../../../pkgs/local-models { inherit manifest modelsDir; })
      (pkgs.callPackage ../../../../pkgs/tool-call-check {
        inherit port;
        models = chatModels;
      })
    ];
  };
}
