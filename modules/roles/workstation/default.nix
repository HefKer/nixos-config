{ config, lib, ... }:
let
  cfg = config.custom.roles.workstation;
in
{
  imports = [
    ./audio.nix
    ./bluetooth.nix
    ./build-priority.nix
    ./chromium.nix
    ./development
    ./dictation.nix
    ./display.nix
    ./firmware.nix
    ./fonts.nix
    ./input.nix
    ./mic-watch.nix
    ./muted-talk.nix
    ./networking.nix
    ./packages.nix
    ./printing.nix
    ./rebuild-notify.nix
    ./say.nix
    ./spotify.nix
    ./smart-status.nix
    ./stale-apps-notify.nix
    ./storage.nix
    ./syncthing.nix
    ./torrent-scan.nix
    ./vpn.nix
    ./window-volume.nix
    ./gaming
    ./local-ai
    ./virtualization
  ];

  options.custom.roles.workstation = with lib; {
    enable = mkEnableOption "the workstation role";
  };

  config.assertions =
    map
      (sub: {
        assertion = cfg.${sub}.enable -> cfg.enable;
        message = "custom.roles.workstation.${sub}.enable requires custom.roles.workstation.enable";
      })
      [
        "development"
        "gaming"
        "local-ai"
        "virtualization"
      ]
    # Syncthing, Sunshine and the phone link reach peers over tailscale0 only.
    ++ [
      {
        assertion = cfg.enable -> config.custom.tailscale.enable;
        message = "custom.roles.workstation.enable requires custom.tailscale.enable";
      }
    ];
}
