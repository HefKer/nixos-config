{
  consts,
  lib,
  pkgs,
  secrets,
  ...
}:
{
  sops.secrets.csa-notion-backup = secrets.sharedUserSecret "csa-notion-backup";

  # Only this host runs it: Syncthing carries the repo, and two hosts committing would conflict.
  systemd.user.services.csa-notion-backup = {
    description = "Back up CSA's Notion workspace into its git repo";
    path = [
      pkgs.git
      pkgs.libnotify
    ];
    serviceConfig = {
      Type = "oneshot";
      ExecStart = "${lib.getExe pkgs.python3} ${consts.home}/dev/_csa/csa-notion-backup/backup.py";
      TimeoutStartSec = "2h";
      Nice = 10;
    };
  };

  systemd.user.timers.csa-notion-backup = {
    description = "Back up CSA's Notion workspace weekly";
    wantedBy = [ "timers.target" ];
    timerConfig = {
      OnCalendar = "Sun 12:00";
      Persistent = true;
      RandomizedDelaySec = "10min";
    };
  };
}
