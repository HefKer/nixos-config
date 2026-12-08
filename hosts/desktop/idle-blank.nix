{ config, lib, ... }:
let
  # The AW2725D OLED, the main screen; blanked against burn-in. DP-2 is left alone.
  output = "DP-1";
  idleSeconds = 300;
in
{
  systemd.user.services.idle-blank = {
    description = "Black out ${output} when idle, against OLED burn-in";
    wantedBy = [ "graphical-session.target" ];
    partOf = [ "graphical-session.target" ];
    after = [ "graphical-session.target" ];
    environment = {
      IDLE_BLANK_OUTPUT = output;
      IDLE_BLANK_SECONDS = toString idleSeconds;
    };
    serviceConfig = {
      ExecStart = "${lib.getExe' config.programs.dux-shell.quickshell.package "qs"} -p ${./idle-blank.qml}";
      Restart = "on-failure";
      RestartSec = 5;
    };
  };
}
