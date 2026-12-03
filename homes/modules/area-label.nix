{
  lib,
  osConfig,
  pkgs,
  ...
}:
let
  area-label = pkgs.callPackage ../../pkgs/area-label { };
  # One host asks, so an issue is sent to TypeSafe once, not once per machine.
  asks = osConfig.custom.platform == "desktop";
in
{
  home.packages = [ area-label ];

  systemd.user.services.area-label = lib.mkIf asks {
    Unit.Description = "Give new nixos-issues issues an area label from Jev's answers";
    Service = {
      Type = "oneshot";
      ExecStart = lib.getExe area-label;
    };
  };

  systemd.user.timers.area-label = lib.mkIf asks {
    Unit.Description = "Area-label new issues hourly";
    Timer = {
      OnCalendar = "hourly";
      Persistent = true;
      # The user manager has no network-online.target, so the login run waits a little instead.
      OnStartupSec = "5min";
    };
    Install.WantedBy = [ "timers.target" ];
  };
}
