{ config, lib, ... }:
{
  # On by default since every host but a guest machine joins the tailnet; off drops tailscaled and `--ssh`, so the workstation role, whose modules open ports on tailscale0, asserts it on (nixos-issues#338).
  options.custom.tailscale.enable =
    lib.mkEnableOption "Tailscale, with Tailscale SSH as the remote admin path"
    // {
      default = true;
    };

  config = {
    services = {
      openssh = {
        enable = true;

        # Port 22 stays closed to the LAN: Tailscale SSH (extraSetFlags = [ "--ssh" ]) handles remote access, and a host with it off is administered locally.
        openFirewall = false;

        settings = {
          # Keys only — no password brute-force surface.
          PasswordAuthentication = false;
          KbdInteractiveAuthentication = false;
          # Root cannot log in at all (default is "prohibit-password").
          PermitRootLogin = "no";
        };
      };

      tailscale = lib.mkIf config.custom.tailscale.enable {
        enable = true;
        # SSH access is the tailnet policy's call (admin console): `accept`, not the 12h `check`, as nonroot only, since Tailscale SSH bypasses sshd's PermitRootLogin (nixos-issues#140).
        extraSetFlags = [ "--ssh" ];
      };
    };

    # nsncd queues every lookup behind its workers; a DNS burst starved passwd lookups (nixos-issues#46).
    systemd.services.nscd.environment.NSNCD_WORKER_COUNT = "32";
  };
}
