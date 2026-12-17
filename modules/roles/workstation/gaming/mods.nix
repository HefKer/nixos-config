{
  config,
  lib,
  pkgs,
  secrets,
  ...
}:
let
  cfg = config.custom.roles.workstation.gaming;
in
{
  config = lib.mkIf cfg.enable {
    environment.systemPackages = [
      (pkgs.callPackage ../../../../pkgs/mod { inherit (cfg.mods) dir; })
    ];

    # `mod fetch` reads it from /run/secrets to download Nexus files; a free account also needs the site's nxm:// link.
    sops.secrets.nexus-api-key = secrets.sharedUserSecret "nexus-api-key";
  };
}
