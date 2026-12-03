{
  config,
  lib,
  pkgs,
  ...
}:
let
  mangohud = lib.getExe' pkgs.mangohud "mangohud";

  # Keyed by Steam app ID (the number in the store URL); name is for reading only.
  games = {
    "1281930" = {
      name = "tModLoader";
      # Native Wayland, so an xwayland-satellite crash can't take the game down.
      env.SDL_VIDEODRIVER = "wayland";
    };
    "1030300" = {
      name = "Hollow Knight: Silksong";
      wrap = [ mangohud ];
    };
  };
in
{
  config = lib.mkIf config.custom.roles.workstation.gaming.enable {
    environment.systemPackages = [ (pkgs.callPackage ../../../../pkgs/game-env { inherit games; }) ];
  };
}
