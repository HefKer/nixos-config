{ lib, pkgs, ... }:
let
  call-overlay = pkgs.callPackage ../../pkgs/call-overlay { };
in
{
  home.packages = [ call-overlay ];

  systemd.user.services.call-overlay = {
    Unit = {
      Description = "Move the call overlay to the focused workspace";
      PartOf = [ "graphical-session.target" ];
      After = [ "graphical-session.target" ];
    };
    Service = {
      ExecStart = "${lib.getExe call-overlay} follow";
      # The event stream ends when niri restarts; come back on the new socket.
      Restart = "always";
      RestartSec = 2;
    };
    Install.WantedBy = [ "graphical-session.target" ];
  };
}
