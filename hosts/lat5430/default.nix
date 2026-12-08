{
  imports = [
    ./boot.nix
    ./disks.nix
    ./hardware.nix
    ./session.nix
    ./users.nix
  ];

  system.stateVersion = "25.11";
  networking.hostName = "lat5430";

  custom.platform = "laptop";
  # Others use this laptop, so it stays off the tailnet; it is administered by local login only (nixos-issues#338).
  custom.tailscale.enable = false;
}
