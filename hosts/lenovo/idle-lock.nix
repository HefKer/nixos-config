{
  config,
  lib,
  pkgs,
  ...
}:
let
  idleSeconds = 300;
  lockUnlessLidAwake = pkgs.writeShellScript "lock-unless-lid-awake" ''
    ${lib.getExe' config.systemd.package "systemctl"} --user is-active -q lid-awake \
      || ${lib.getExe' config.systemd.package "loginctl"} lock-session
  '';
in
{
  systemd.user.services.idle-lock = {
    description = "Lock the session when idle, unless lid-awake is on";
    wantedBy = [ "graphical-session.target" ];
    partOf = [ "graphical-session.target" ];
    after = [ "graphical-session.target" ];
    serviceConfig = {
      # swayidle honors Wayland idle inhibitors only, not lid-awake's logind one, hence the unit check.
      ExecStart = "${lib.getExe pkgs.swayidle} -w timeout ${toString idleSeconds} ${lockUnlessLidAwake}";
      Restart = "on-failure";
      RestartSec = 5;
    };
  };
}
