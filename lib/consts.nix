rec {
  timeZone = "America/Chicago";
  defaultLocale = "en_US.UTF-8";
  username = "hefker";
  home = "/home/${username}";
  # The phone's Tailscale address: fixed for the device, unlike its LAN lease on a randomized MAC.
  phoneTailnetIp = "100.87.103.16";
  # LAN addresses the router's DHCP reservations pin; the hosts themselves run plain DHCP.
  lanIps = {
    hub = "192.168.8.10";
    pi = "192.168.8.11";
  };
  # Public half of nix-signing-key in secrets/desktop.yaml, which signs what the desktop builds; null until the pair is generated, which comes before a headless host is installed: without it the host refuses the rebuild that would add it.
  nixSigningPublicKey = null;
  # One SSH key per admin device, each allowed to log in to every headless host.
  adminKeys = {
    desktop = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIIfcIrs5G8UEYsliDteDcoVvDlrYhsyz4oFvSA5N/Nz6 desktop";
    lenovo = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIGKKbCOdUX1F7QBSmHiiaxrKKJqjHIplJIb2ZN29dn/u lenovo";
    phone = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIDhWytcGPfndq/mfSHco3eSsEjv+/GJ12aEYUh1U4dKE phone";
  };
}
