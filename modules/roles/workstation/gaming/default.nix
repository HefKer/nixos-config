{ lib, consts, ... }:
{
  imports = [
    ./steam-config.nix
    ./mods
    ./packages.nix
  ];

  options.custom.roles.workstation.gaming = with lib; {
    enable = mkEnableOption "the gaming sub-role";
    mods.dir = mkOption {
      type = types.str;
      default = "${consts.home}/.local/share/mods";
      description = "Where `mod fetch` keeps its archive (archive/, the unit to back up) and the Nix store roots for it (roots/); also each modded game's overlay dirs (overlay/), Proton prefix (prefix/) and settings and saves backups (backup/).";
    };
    mods.library = mkOption {
      type = types.str;
      default = "${consts.home}/.local/share/Steam/steamapps";
      description = "The Steam library's steamapps dir holding the modded games.";
    };
  };
}
