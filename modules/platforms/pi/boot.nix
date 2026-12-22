{ config, lib, ... }:
{
  config = lib.mkIf (config.custom.platform == "pi") {
    nixpkgs.hostPlatform = "aarch64-linux";

    # boot.kernelPackages stays unset: the default mainline kernel is cached for aarch64, and the vendor kernel through nixos-raspberrypi is the fallback if a board won't boot it (docs/homelab/plan.md §8).
    boot.loader = {
      grub.enable = false;
      generic-extlinux-compatible.enable = true;
    };

    # The card layout nixpkgs' sd-card image writes, the root found by the label it gives it.
    fileSystems."/" = {
      device = "/dev/disk/by-label/NIXOS_SD";
      fsType = "ext4";
      options = [ "noatime" ];
    };
  };
}
