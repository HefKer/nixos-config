{ config, ... }:
{
  sops.secrets = {
    school-user = { };
    school-pw = { };
  };
  # NetworkManager substitutes $HCC_* in the profile below from this env file; root-owned, as ensure-profiles runs as root.
  sops.templates."hcc-wifi.env".content = ''
    HCC_IDENTITY=${config.sops.placeholder.school-user}
    HCC_PASSWORD=${config.sops.placeholder.school-pw}
  '';

  # Home and campus Wi-Fi share wlan0, so no per-interface rule tells them apart: KDE Connect and LocalSend answer over Tailscale only.
  programs.kdeconnect.openFirewall = false;
  programs.localsend.openFirewall = false;
  networking.firewall.interfaces.${config.services.tailscale.interfaceName} =
    let
      kdeConnect = [
        {
          from = 1714;
          to = 1764;
        }
      ];
      localSend = [ 53317 ];
    in
    {
      allowedTCPPortRanges = kdeConnect;
      allowedUDPPortRanges = kdeConnect;
      allowedTCPPorts = localSend;
      allowedUDPPorts = localSend;
    };

  # Sunshine pulls Avahi in; on an untrusted LAN it neither answers mDNS nor announces lenovo's addresses. Moonlight adds hosts by IP.
  services.avahi = {
    openFirewall = false;
    settings.publish.publish-addresses = false;
  };

  networking.networkmanager = {
    ensureProfiles = {
      environmentFiles = [ config.sops.templates."hcc-wifi.env".path ];
      profiles = {
        "HCCprivate" = {
          connection = {
            id = "HCCprivate";
            type = "wifi";
            autoconnect = "true";
            # DMS sets priority 100 on any network joined through it, HCCpublic included; above that, NM picks HCCprivate when both are in range.
            autoconnect-priority = "200";
          };
          wifi = {
            mode = "infrastructure";
            ssid = "HCCprivate";
          };
          wifi-security = {
            key-mgmt = "wpa-eap";
            auth-alg = "open";
          };
          "802-1x" = {
            eap = "peap";
            identity = "$HCC_IDENTITY";
            ca-cert = "/etc/ssl/certs/ca-certificates.crt";
            domain-suffix-match = "hccs.edu";
            phase2-auth = "mschapv2";
            phase2-subject-match = "";
            password = "$HCC_PASSWORD";
          };
          ipv4.method = "auto";
          ipv6 = {
            addr-gen-mode = "stable-privacy";
            method = "auto";
          };
        };
      };
    };
  };
}
