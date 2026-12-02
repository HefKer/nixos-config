{
  config,
  lib,
  pkgs,
  ...
}:
let
  classMode = pkgs.callPackage ../../pkgs/class-mode {
    dms = config.programs.dux-shell.package;
  };
in
{
  systemd.user.services.class-mode = {
    description = "DND and muted speakers while on campus Wi-Fi";
    wantedBy = [ "graphical-session.target" ];
    partOf = [ "graphical-session.target" ];
    after = [
      "graphical-session.target"
      "pipewire.service"
    ];
    wants = [ "pipewire.service" ];
    serviceConfig = {
      ExecStart = "${lib.getExe classMode} watch ${config.networking.networkmanager.ensureProfiles.profiles.HCCprivate.connection.id}";
      # Also covers DMS not answering IPC yet at login.
      Restart = "always";
      RestartSec = 5;
    };
  };
}
