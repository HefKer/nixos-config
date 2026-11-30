{ consts, ... }:
{
  fileSystems = {
    "/boot" = {
      device = "/dev/disk/by-uuid/6BD9-EC59";
      fsType = "vfat";
      options = [
        "fmask=0077"
        "dmask=0077"
      ];
    };

    "/" = {
      device = "/dev/disk/by-uuid/735b1e45-23f8-4f92-8cb7-f8f1b32d65f8";
      fsType = "ext4";
    };

    # The second 970 EVO, holding the Steam library; nofail, so boot goes on without it.
    "/games" = {
      device = "/dev/disk/by-label/games";
      fsType = "ext4";
      options = [ "nofail" ];
    };
  };

  # Runs after the mount, so it sets the owner of the filesystem's root, not of the directory beneath it.
  systemd.tmpfiles.settings.games."/games".d = {
    user = consts.username;
    group = "users";
    mode = "0755";
  };

  swapDevices = [
    { device = "/dev/disk/by-uuid/dfdb6027-c9b0-43c9-aa2a-063274b49864"; }
  ];

  zramSwap.enable = true;
}
