{ config, lib, ... }:
let
  cfg = config.custom.roles.workstation;
in
{
  # Nothing installs firmware unasked: fwupd-refresh.timer only fetches LVFS metadata; `fwupdmgr update` stays manual.
  config = lib.mkIf cfg.enable {
    services.fwupd.enable = true;
  };
}
