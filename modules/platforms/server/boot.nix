{ config, lib, ... }:
{
  config = lib.mkIf (config.custom.platform == "server") {
    # boot.kernelPackages stays unset: the default LTS kernel is the one out-of-tree ZFS supports.
    boot.loader = {
      systemd-boot.enable = true;
      efi.canTouchEfiVariables = true;
    };

    hardware.enableRedistributableFirmware = lib.mkDefault true;
  };
}
