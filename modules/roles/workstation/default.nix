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
    ./fonts.nix
    ./input.nix
    ./mic-mute-warn.nix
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
    ++ [
      {
        assertion = cfg.gaming.tablet.enable -> cfg.gaming.enable;
        message = "custom.roles.workstation.gaming.tablet.enable requires custom.roles.workstation.gaming.enable";
      }
      {
        assertion = cfg.development.flake-update-check.enable -> cfg.development.enable;
        message = "custom.roles.workstation.development.flake-update-check.enable requires custom.roles.workstation.development.enable";
      }
    ];
}
