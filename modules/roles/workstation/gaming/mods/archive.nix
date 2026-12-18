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
      (pkgs.callPackage ../../../../../pkgs/mod {
        inherit (cfg.mods) dir;
        # A free account also needs the site's nxm:// link.
        keyFile = "/run/secrets/nexus-api-key";
        nix = config.nix.package;
      })
    ];

    sops.secrets.nexus-api-key = secrets.sharedUserSecret "nexus-api-key";
  };
}
