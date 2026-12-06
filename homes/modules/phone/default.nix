{
  config,
  lib,
  osConfig,
  pkgs,
  ...
}:
let
  cfg = config.custom.home.phone;
  phone = pkgs.callPackage ../../../pkgs/phone { tailscale = osConfig.services.tailscale.package; };
  automations = pkgs.callPackage ./automations.nix { inherit phone; };
  # This host's tailnet address, kept where Syncthing's peers already dial it.
  tailnetAddress = (import ../syncthing/table.nix).peers.${osConfig.networking.hostName}.address;
  vault = "${config.home.homeDirectory}/${(import ../syncthing/table.nix).folders.polaris.path}";
  lanToken = osConfig.sops.secrets.phone-context-token or null;
in
{
  options.custom.home.phone = {
    enable = lib.mkEnableOption "the phone automations this host runs";
    contextPort = lib.mkOption {
      type = lib.types.port;
      default = 8377;
      description = "TCP port, on this host's tailnet address, where the phone posts its context.";
    };
    contextLan = lib.mkOption {
      type = lib.types.nullOr (
        lib.types.submodule {
          options = {
            address = lib.mkOption {
              type = lib.types.str;
              description = "This host's fixed LAN address, which the phone's Tasker project names.";
            };
            interface = lib.mkOption {
              type = lib.types.str;
              description = "The interface holding that address, the only one whose firewall opens the port.";
            };
          };
        }
      );
      default = null;
      description = ''
        Where the phone posts its context, on the same port, when Tailscale is down on it (Proton VPN holding its one VPN slot).
        A LAN post must carry the sops secret `phone-context-token` from this host's secrets file; with that key absent, nothing listens there.
      '';
    };
  };

  config = lib.mkIf cfg.enable {
    custom.health.probes.phone-adb.script = automations.adbProbe;
    custom.health.probes.phone-baseline.script = automations.baselineProbe;

    # The phone's Termux can only read what lands under /sdcard, and the vault is the folder already synced there.
    home.activation.phoneTermuxScripts = lib.hm.dag.entryAfter [ "writeBoundary" ] ''
      run ${lib.getExe automations.termuxDeliver} ${../../../phone/termux} ${lib.escapeShellArg "${vault}/.polaris/termux"}
    '';

    systemd.user.services.phone-settings-changes = {
      Unit.Description = "Record the settings the phone's Settings app changed";
      Service = {
        Type = "oneshot";
        ExecStart = lib.getExe automations.settingsChanges;
      };
    };

    systemd.user.sockets.phone-context = {
      Unit.Description = "Hear the phone's context on the tailnet address";
      Socket = {
        ListenStream = "${tailnetAddress}:${toString cfg.contextPort}";
        # The address appears only once tailscaled is up, which can be after this socket starts.
        FreeBind = true;
        Accept = true;
        MaxConnections = 4;
      };
      Install.WantedBy = [ "sockets.target" ];
    };

    systemd.user.services."phone-context@" = {
      Unit.Description = "Record one context post from the phone";
      Service = {
        ExecStart = "${phone}/bin/phone-context receive";
        StandardInput = "socket";
        StandardOutput = "socket";
        StandardError = "journal";
        RuntimeMaxSec = 30;
      };
    };

    systemd.user.sockets.phone-context-lan = lib.mkIf (cfg.contextLan != null && lanToken != null) {
      Unit.Description = "Hear the phone's context on the LAN address when Tailscale is down on the phone";
      Socket = {
        ListenStream = "${cfg.contextLan.address}:${toString cfg.contextPort}";
        # A DHCP lease can land after this socket starts.
        FreeBind = true;
        Accept = true;
        MaxConnections = 4;
      };
      Install.WantedBy = [ "sockets.target" ];
    };

    systemd.user.services."phone-context-lan@" = lib.mkIf (cfg.contextLan != null && lanToken != null) {
      Unit.Description = "Record one context post from the phone over the LAN";
      Service = {
        ExecStart = "${phone}/bin/phone-context receive --token-file ${lanToken.path}";
        StandardInput = "socket";
        StandardOutput = "socket";
        StandardError = "journal";
        RuntimeMaxSec = 30;
      };
    };

    systemd.user.timers.phone-settings-changes = {
      Unit.Description = "Record the phone's settings changes every 30 minutes";
      Timer.OnCalendar = "*:0/30";
      Install.WantedBy = [ "timers.target" ];
    };
  };
}
