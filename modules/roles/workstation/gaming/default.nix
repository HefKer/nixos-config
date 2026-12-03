{ lib, ... }:
{
  imports = [
    ./game-env.nix
    ./packages.nix
  ];

  options.custom.roles.workstation.gaming = with lib; {
    enable = mkEnableOption "the gaming sub-role";
  };
}
