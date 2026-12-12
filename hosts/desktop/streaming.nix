# Sunshine streams the Dell (DP-1) alone: the vertical AORUS (DP-2) is off while a stream runs, and niri moves its workspaces back when it returns.
{ config, ... }:
let
  niri = "${config.programs.niri.package}/bin/niri";
  outputOn = state: "${niri} msg output DP-2 ${state}";
in
{
  services.sunshine.settings = {
    # Portal capture asks for a screen in a dialog on the desktop, which no one is there to answer remotely.
    capture = "wlr";
    output_name = "DP-1";
    # undo runs when Moonlight quits the app, not on a plain disconnect.
    global_prep_cmd = builtins.toJSON [
      {
        do = outputOn "off";
        undo = outputOn "on";
      }
    ];
  };

  # Stopping Sunshine brings DP-2 back even after a disconnect without quitting.
  systemd.user.services.sunshine.serviceConfig.ExecStopPost = outputOn "on";
}
