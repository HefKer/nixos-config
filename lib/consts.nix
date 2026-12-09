rec {
  timeZone = "America/Chicago";
  defaultLocale = "en_US.UTF-8";
  username = "hefker";
  home = "/home/${username}";
  # The phone's Tailscale address: fixed for the device, unlike its LAN lease on a randomized MAC.
  phoneTailnetIp = "100.87.103.16";
}
