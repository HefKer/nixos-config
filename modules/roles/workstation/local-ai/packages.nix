{
  config,
  lib,
  pkgs,
  inputs,
  ...
}:
let
  cfg = config.custom.roles.workstation.local-ai;
  llm-agents = inputs.llm-agents.packages.${pkgs.stdenv.hostPlatform.system};
in
{
  config = lib.mkIf cfg.enable {
    environment.systemPackages = [
      pkgs.lmstudio
      # Coding agent with a ~1k-token prompt, pointed at llama-swap by dots/pi.
      llm-agents.pi
    ];
  };
}
