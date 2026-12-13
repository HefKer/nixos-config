{
  imports = [
    ./disks.nix
    ./hardware.nix
  ];

  system.stateVersion = "27.05";
  networking.hostName = "hub";

  custom = {
    platform = "server";
    roles.headless.enable = true;
  };
}
