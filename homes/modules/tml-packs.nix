{ lib, pkgs, ... }:
let
  tml-packs = pkgs.callPackage ../../pkgs/tml-packs { };
in
{
  home.packages = [ tml-packs ];

  systemd.user.services.tml-packs = {
    Unit.Description = "Download and update the tModLoader mods packs.txt names, then rebuild the packs";
    Service = {
      Type = "oneshot";
      ExecStart = lib.getExe tml-packs;
      TimeoutStartSec = "1h";
    };
  };

  systemd.user.timers.tml-packs = {
    Unit.Description = "Update tModLoader mods daily";
    Timer = {
      OnCalendar = "daily";
      Persistent = true;
      RandomizedDelaySec = "1h";
    };
    Install.WantedBy = [ "timers.target" ];
  };
}
