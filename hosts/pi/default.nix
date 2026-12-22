{
  system.stateVersion = "27.05";
  networking.hostName = "pi";

  custom = {
    platform = "pi";
    roles.headless.enable = true;
    # Plain key SSH on the LAN alone: a resolver serves nothing off it (docs/homelab/plan.md §4).
    tailscale.enable = false;
  };
}
