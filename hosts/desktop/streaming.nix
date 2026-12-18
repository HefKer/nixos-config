# Sunshine streams the Dell (DP-1) alone: the vertical AORUS (DP-2) is off while a stream runs, and niri moves its workspaces back when it returns.
{ config, ... }:
let
  niri = "${config.programs.niri.package}/bin/niri";
  output = name: action: "${niri} msg output ${name} ${action}";
  # DP-1's home position, mirroring dots/niri/.config/niri/dms/outputs.kdl.
  dp1Home = "position set 1440 442";
in
{
  services.sunshine.settings = {
    # Portal capture asks for a screen in a dialog on the desktop, which no one is there to answer remotely.
    capture = "wlr";
    output_name = "DP-1";
    # undo runs when Moonlight quits the app, not on a plain disconnect.
    global_prep_cmd = builtins.toJSON [
      {
        do = output "DP-2" "off";
        undo = output "DP-2" "on";
      }
      # Sunshine adds DP-1's offset to absolute mouse coordinates but niri maps them onto DP-1 alone, so at 1440,442 the stream's left third was out of reach.
      {
        do = output "DP-1" "position set 0 0";
        undo = output "DP-1" dp1Home;
      }
    ];
  };

  # Stopping Sunshine restores both screens even after a disconnect without quitting.
  systemd.user.services.sunshine.serviceConfig.ExecStopPost = [
    (output "DP-2" "on")
    (output "DP-1" dp1Home)
  ];
}
