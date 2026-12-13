{ inputs, ... }:
{
  imports = [ inputs.disko.nixosModules.disko ];

  # The system disk alone, unmirrored: a dead SSD is a reinstall from the flake, and the data pool is made by hand, outside disko.
  disko.devices.disk.system = {
    # Placeholder until the installer reads the 1 TB SSD's real id (nixos-issues#420); no such device exists, so an install against it stops before erasing anything.
    device = "/dev/disk/by-id/ata-SYSTEM-SSD-ID-NOT-READ-YET";
    type = "disk";
    content = {
      type = "gpt";
      partitions = {
        ESP = {
          type = "EF00";
          size = "1G";
          content = {
            type = "filesystem";
            format = "vfat";
            mountpoint = "/boot";
            mountOptions = [ "umask=0077" ];
          };
        };
        root = {
          size = "100%";
          content = {
            type = "filesystem";
            format = "ext4";
            mountpoint = "/";
          };
        };
      };
    };
  };
}
