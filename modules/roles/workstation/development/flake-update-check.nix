{
  config,
  consts,
  lib,
  pkgs,
  ...
}:
let
  cfg = config.custom.roles.workstation.development.flake-update-check;
  flakeUpdateCheck = pkgs.callPackage ../../../../pkgs/flake-update-check {
    dms = config.programs.dux-shell.package;
    nix = config.nix.package;
    repo = "${consts.home}/nixos";
  };
in
{
  options.custom.roles.workstation.development.flake-update-check = with lib; {
    enable = mkEnableOption "a weekly flake.lock bump checked in a scratch worktree, reported before anyone rebuilds";
  };

  config = lib.mkIf cfg.enable {
    environment.systemPackages = [ flakeUpdateCheck ];

    systemd.user = {
      services.flake-update-check = {
        description = "Bump flake.lock in a scratch worktree, check and build every host, and report";
        serviceConfig = {
          Type = "oneshot";
          ExecStart = lib.getExe flakeUpdateCheck;
          Nice = 19;
          CPUSchedulingPolicy = "idle";
          IOSchedulingClass = "idle";
        };
      };
      timers.flake-update-check = {
        wantedBy = [ "timers.target" ];
        timerConfig = {
          OnCalendar = "weekly";
          Persistent = true;
          RandomizedDelaySec = "1h";
        };
      };
    };
  };
}
