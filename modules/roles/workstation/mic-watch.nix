{
  config,
  lib,
  pkgs,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  micWatch = pkgs.callPackage ../../../pkgs/mic-watch {
    dms = config.programs.dux-shell.package;
  };
in
{
  config = lib.mkIf cfg.enable {
    systemd.user.services.mic-watch = {
      description = "Toast when an app starts recording from a muted mic";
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
        ExecStart = lib.getExe micWatch;
        Restart = "always";
        RestartSec = 2;
      };
    };
  };
}
