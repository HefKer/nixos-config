{
  config,
  lib,
  pkgs,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  staleApps = pkgs.callPackage ../../../pkgs/stale-apps { nix = config.nix.package; };
  audioPending = pkgs.callPackage ../../../pkgs/audio-pending { };
  restartApp = pkgs.callPackage ../../../pkgs/restart-app { stale-apps = staleApps; };
  notify = pkgs.writeShellApplication {
    name = "stale-apps-notify";
    runtimeInputs = [
      audioPending
      pkgs.coreutils
      pkgs.libnotify
      restartApp
      staleApps
    ];
    text = ''
      stale=$(stale-apps)
      audio=$(audio-pending)
      if [ -n "$audio" ]; then stale+="''${stale:+$'\n'}PipeWire (new $audio)"; fi
      [ -n "$stale" ] || exit 0
      # The button only answers while notify-send waits; 10 min bounds that if the notification is never closed.
      pick=$(timeout 600 notify-send -a NixOS -A restart="Restart one" "Restart to update" "''${stale//$'\n'/, }") || exit 0
      if [ "$pick" = restart ]; then restart-app; fi
    '';
  };
in
{
  config = lib.mkIf cfg.enable {
    environment.systemPackages = [
      audioPending
      restartApp
      staleApps
    ];

    # Started by the nixos-rebuild wrapper (rebuild-notify.nix): a path unit on /run/current-system misses switches, as systemd re-executes right after the link changes.
    systemd.user.services.stale-apps-notify = {
      description = "Notify when running apps are older builds than the current system ships";
      restartIfChanged = false;
      serviceConfig = {
        Type = "oneshot";
        ExecStart = lib.getExe notify;
      };
    };
  };
}
