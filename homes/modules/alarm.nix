{
  config,
  lib,
  osConfig,
  pkgs,
  ...
}:
let
  store = "${config.home.homeDirectory}/${(import ./syncthing/table.nix).folders.alarms.path}";
  alarm = pkgs.callPackage ../../pkgs/alarm { inherit store; };
  gcal-alarms = pkgs.callPackage ../../pkgs/gcal-alarms {
    inherit alarm;
    urlFile = osConfig.sops.secrets.gcal-ics-url.path;
  };
  hasFeed = osConfig.sops.secrets ? gcal-ics-url;
in
{
  home.packages = [ alarm ] ++ lib.optional hasFeed gcal-alarms;

  # Transient timers die with the user manager, so login rebuilds them from the files.
  systemd.user.services.alarm-sync = {
    Unit.Description = "Mirror the synced alarm files as systemd timers";
    Service = {
      Type = "oneshot";
      ExecStart = "${lib.getExe alarm} sync";
    };
    Install.WantedBy = [ "default.target" ];
  };

  systemd.user.paths.alarm-sync = {
    Unit.Description = "Re-sync the alarm timers when an alarm file changes, here or on another host";
    Path = {
      PathChanged = [ store ];
      MakeDirectory = true;
    };
    Install.WantedBy = [ "default.target" ];
  };

  # Both workstations run it: each writes the same bytes for the same event, so Syncthing converges.
  systemd.user.services.gcal-alarms = lib.mkIf hasFeed {
    Unit.Description = "Set alarms 10 minutes before today's Google Calendar events";
    Service = {
      Type = "oneshot";
      ExecStart = lib.getExe gcal-alarms;
    };
  };

  systemd.user.timers.gcal-alarms = lib.mkIf hasFeed {
    Unit.Description = "Refresh today's calendar alarms hourly and at login";
    Timer = {
      OnCalendar = "hourly";
      Persistent = true;
      # The user manager has no network-online.target, so the login run waits a little instead.
      OnStartupSec = "2min";
    };
    Install.WantedBy = [ "timers.target" ];
  };
}
