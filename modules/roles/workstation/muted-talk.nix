{
  config,
  lib,
  pkgs,
  ...
}:
let
  cfg = config.custom.roles.workstation;
in
{
  config = lib.mkIf cfg.enable {
    systemd.user.services.muted-talk = {
      description = "Toast and flash the bar's mic icon when talking into the muted mic during a call";
      wantedBy = [ "graphical-session.target" ];
      partOf = [
        "graphical-session.target"
        "pipewire.service"
      ];
      after = [
        "graphical-session.target"
        "pipewire.service"
      ];
      serviceConfig = {
        ExecStart = lib.getExe (
          pkgs.callPackage ../../../pkgs/muted-talk { dms = config.programs.dux-shell.package; }
        );
        Restart = "always";
        RestartSec = 2;
      };
    };
  };
}
