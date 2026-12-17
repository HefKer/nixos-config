{ lib, consts, ... }:
{
  imports = [
    ./steam-config.nix
    ./mods.nix
    ./packages.nix
  ];

  options.custom.roles.workstation.gaming = with lib; {
    enable = mkEnableOption "the gaming sub-role";
    mods.dir = mkOption {
      type = types.str;
      default = "${consts.home}/.local/share/mods";
      description = "Where `mod fetch` keeps its archive (archive/, the unit to back up) and the Nix store roots for it (roots/).";
    };
  };
}
