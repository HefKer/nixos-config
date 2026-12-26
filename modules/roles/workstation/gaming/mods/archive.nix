{
  config,
  consts,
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
        inherit (cfg.mods) dir picks;
        # A free account also needs the site's nxm:// link.
        keyFile = "/run/secrets/nexus-api-key";
        # The checkout, so `mod outdated` sees an entry before the rebuild that deploys it.
        lists = "${consts.home}/nixos/modules/roles/workstation/gaming/mods";
        nix = config.nix.package;
      })
    ];

    sops.secrets.nexus-api-key = secrets.sharedUserSecret "nexus-api-key";
  };
}
