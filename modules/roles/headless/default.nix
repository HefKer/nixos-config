{
  config,
  lib,
  consts,
  ...
}:
let
  cfg = config.custom.roles.headless;
in
{
  options.custom.roles.headless.enable =
    lib.mkEnableOption "the headless role: a host with no one sitting at it, administered over LAN SSH";

  config = lib.mkIf cfg.enable {
    # Core keeps port 22 closed for hosts reached by Tailscale SSH; here LAN SSH is the path that must work with the tailnet down.
    networking.firewall.allowedTCPPorts = [ 22 ];

    # consts.adminKeys is the whole list: a hand-written ~/.ssh/authorized_keys on the host adds nothing.
    services.openssh.authorizedKeysInHomedir = false;

    # Declared users only, so the sops hash stays the password; a mutable host would keep whatever `passwd` last set.
    users.mutableUsers = false;

    users.users.${consts.username} = {
      openssh.authorizedKeys.keys = builtins.attrValues consts.adminKeys;
      hashedPasswordFile = config.sops.secrets.user-password-hash.path;
    };

    # sudo asks for this password, and it makes a keyboard and monitor a working rescue; from secrets/<host>.yaml.
    sops.secrets.user-password-hash.neededForUsers = true;

    # `--target-host` copies as the SSH user, whose store paths need a trusted signature; nix.settings.trusted-users would skip that but amounts to root without the sudo password.
    nix.settings.extra-trusted-public-keys = lib.optional (
      consts.nixSigningPublicKey != null
    ) consts.nixSigningPublicKey;

    programs.vim.defaultEditor = true;

    assertions = [
      {
        assertion = consts.adminKeys != { };
        message = "custom.roles.headless.enable needs at least one key in consts.adminKeys, or nothing can log in over SSH";
      }
      {
        assertion = !config.custom.roles.workstation.enable;
        message = "custom.roles.headless.enable and custom.roles.workstation.enable describe different kinds of machine; pick one";
      }
    ];
  };
}
