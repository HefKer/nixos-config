{
  config,
  lib,
  consts,
  secrets,
  ...
}:
let
  cfg = config.custom.roles.workstation.development;
  phone = config.home-manager.users.${consts.username}.custom.home.phone;
  lanFallback =
    phone.contextLan != null && secrets.hasKey config.sops.defaultSopsFile "phone-context-token";
in
{
  config = lib.mkIf (cfg.enable && phone.enable) (
    lib.mkMerge [
      {
        # Tailnet posts are proven by `tailscale whois`; the home service binds the tailnet address (nixos-issues#113).
        networking.firewall.interfaces.${config.services.tailscale.interfaceName}.allowedTCPPorts = [
          phone.contextPort
        ];
      }
      (lib.mkIf lanFallback {
        # LAN posts, for when Proton holds the phone's VPN slot, are proven by this token instead (nixos-issues#332).
        sops.secrets.phone-context-token.owner = consts.username;
        networking.firewall.interfaces.${phone.contextLan.interface}.allowedTCPPorts = [
          phone.contextPort
        ];
      })
    ]
  );
}
