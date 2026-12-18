# Each game's mod list (ADR 0016) placed into its install dir by steam-config-nix, which puts it back after a reinstall.
{
  config,
  lib,
  pkgs,
  ...
}:
let
  lists = {
    cyberpunk-2077 = import ./cyberpunk-2077.nix;
  };

  select = import ./select.nix { inherit lib; };
  tree = pkgs.callPackage ./tree.nix {
    file = pkgs.callPackage ../../../../../pkgs/mod/file.nix { };
  };

  deploy =
    game: list:
    let
      picked = select {
        inherit game;
        inherit (list) mods selection;
      };
      merged = tree {
        inherit game;
        inherit (list) roots;
        inherit (picked) mods;
      };
    in
    {
      inherit (picked) warnings;
      app.${list.appId}.files.game.place = lib.genAttrs list.roots (r: {
        source = "${merged}/${r}";
      });
    };

  deployed = lib.mapAttrsToList deploy lists;
in
{
  imports = [ ./archive.nix ];

  config = lib.mkIf config.custom.roles.workstation.gaming.enable {
    programs.steam.config.apps = lib.mkMerge (map (d: d.app) deployed);
    warnings = lib.concatMap (d: d.warnings) deployed;
  };
}
