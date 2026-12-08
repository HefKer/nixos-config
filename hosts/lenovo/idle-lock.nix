{
  config,
  lib,
  pkgs,
  ...
}:
let
  lockUnlessLidAwake = pkgs.writeShellScript "lock-unless-lid-awake" ''
    ${config.systemd.package}/bin/systemctl --user is-active -q lid-awake \
      || ${config.systemd.package}/bin/loginctl lock-session
  '';
in
{
  systemd.user.services.idle-lock = {
    description = "Lock the session after 5 idle minutes, unless lid-awake is on";
    wantedBy = [ "graphical-session.target" ];
    partOf = [ "graphical-session.target" ];
    after = [ "graphical-session.target" ];
    serviceConfig = {
      # swayidle honors Wayland idle inhibitors only, not lid-awake's logind one, hence the unit check.
      ExecStart = "${lib.getExe pkgs.swayidle} -w timeout 300 ${lockUnlessLidAwake}";
      Restart = "on-failure";
      RestartSec = 5;
    };
  };
}
