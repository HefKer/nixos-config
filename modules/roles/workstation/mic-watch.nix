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
    mic-voice = pkgs.callPackage ../../../pkgs/mic-voice { };
  };
in
{
  config = lib.mkIf cfg.enable {
    systemd.user.services.mic-watch = {
      description = "Toast when an app starts recording from a muted mic; turn the mic voice off when one starts recording the soundboard mic";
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
