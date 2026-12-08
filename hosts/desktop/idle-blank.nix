{ config, lib, ... }:
let
  # The OLED on DP-1, by model as DMS's OLED Bar matches it.
  model = "AW2725D";
  idleSeconds = 300;
in
{
  systemd.user.services.idle-blank = {
    description = "Black out the ${model} OLED when idle";
    wantedBy = [ "graphical-session.target" ];
    partOf = [ "graphical-session.target" ];
    after = [ "graphical-session.target" ];
    environment = {
      IDLE_BLANK_MODEL = model;
      IDLE_BLANK_SECONDS = toString idleSeconds;
    };
    serviceConfig = {
      ExecStart = "${lib.getExe' config.programs.dux-shell.quickshell.package "qs"} -p ${./idle-blank.qml}";
      Restart = "on-failure";
      RestartSec = 5;
    };
  };
}
