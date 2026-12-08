{ config, lib, ... }:
let
  cfg = config.custom.roles.workstation;
in
{
  # fwupd only checks and stages: its timer refreshes LVFS metadata, and firmware goes on by a manual `fwupdmgr update`.
  config = lib.mkIf cfg.enable {
    services.fwupd.enable = true;
  };
}
