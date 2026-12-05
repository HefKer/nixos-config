{
  config,
  lib,
  pkgs,
  consts,
  ...
}:
let
  cfg = config.custom.roles.workstation;

  # A dotfile, so `lrld` applies an edit without a rebuild (ADR-0005).
  keymapDir = "${config.home-manager.extraSpecialArgs.dotfilesRoot}/kanata";

  # Its firmware renamed it from "(ARM)" to "v2"; both stay, so a firmware that flips back still lands in its instance.
  wooting = [
    "Wooting Wooting 60HE v2"
    "Wooting Wooting 60HE (ARM)"
  ];
  # Its other interfaces carry no remappable keys, so neither instance grabs them.
  wootingInterfaces = lib.concatMap (
    name:
    map (suffix: "${name}${suffix}") [
      ""
      " System Control"
      " Consumer Control"
      " Mouse"
    ]
  ) wooting;
  # Unverified guesses: confirm against /proc/bus/input/devices with it plugged in.
  chorders = [
    "CharaChorder CharaChorder One"
    "CharaChorder CharaChorder One Keyboard"
    "CharaChorder CharaChorder Two"
    "CharaChorder CharaChorder Two Keyboard"
  ];

  # dictation.nix types through it; grabbed, its keys would go through the home-row tap-hold.
  dotool = "dotool keyboard";

  quoted = lib.concatMapStringsSep " " (name: ''"${name}"'');

  # Every instance's defcfg beyond its devices; kanata-test simulates with the same.
  defcfg = "process-unmapped-keys yes";

  # A config holds one defcfg and an included file none, so all of it lives here.
  instance =
    name:
    { port, devices }:
    {
      inherit port;
      # Unread, as configFile replaces the file that uses it; non-empty silences a race warning the disjoint defcfgs already rule out.
      devices = [ "unused: devices come from the defcfg" ];
      # Replaces the module's generated file, whose build-time --check can't see an include under $HOME.
      configFile = pkgs.writeText "kanata-${name}.kbd" ''
        (defcfg
          ${devices}
          ${defcfg}
          linux-continue-if-no-devs-found yes)

        (include ${keymapDir}/keymap.kbd)
      '';
    };

  instances = lib.mapAttrs instance {
    wooting = {
      port = 6661;
      devices = "linux-dev-names-include (${quoted wooting})";
    };
    other = {
      port = 6662;
      devices = "linux-dev-names-exclude (${quoted (wootingInterfaces ++ chorders ++ [ dotool ])})";
    };
  };

  units = lib.mapAttrsToList (name: _: "kanata-${name}.service") instances;

  restart = pkgs.writeShellApplication {
    name = "kanata-restart";
    runtimeInputs = [ pkgs.libnotify ];
    text = ''
      failed=()
      # One unit per call: a multi-unit job carries no unit for the polkit rule to match.
      for unit in ${lib.escapeShellArgs units}; do
        systemctl restart "$unit" || failed+=("$unit")
      done
      if ((''${#failed[@]})); then
        notify-send -u critical -a kanata "Kanata failed to restart" "''${failed[*]}"
      else
        notify-send -a kanata "Kanata restarted"
      fi
    '';
  };
in
{
  config = lib.mkIf cfg.enable {
    services.xserver.xkb = {
      layout = "us";
      variant = ""; # Selects a sub-variant of the layout. "" = default. Other options (for "us"): "dvorak", "colemak", "altgr-intl", "intl", "mac", "workman"
    };

    users.users.${consts.username}.extraGroups = [
      "dialout" # Required by CharaChorder
      # use "tty" if "dialout" stops working
    ];

    services.kanata = {
      enable = true;
      keyboards = instances;
    };

    environment.systemPackages = [
      # The keymap viewer, for niri's Mod+/ bind; the home layer's render service draws what it shows.
      (pkgs.callPackage ../../../pkgs/kanata-keymap {
        quickshell = config.programs.dux-shell.quickshell.package;
        ports = lib.mapAttrsToList (_: instance: instance.port) instances;
      })
      # kanata-flag for niri's Mod+Shift+. bind, and the keymap's tests.
      (pkgs.callPackage ../../../pkgs/kanata-misfires {
        inherit keymapDir defcfg;
        kanata = config.services.kanata.package;
        ports = lib.mapAttrs (_: instance: instance.port) instances;
      })
      # For niri's Mod+Shift+Backspace bind, after kanata hangs and gets killed.
      restart
    ];

    # Lets the bind start the system units without a password prompt.
    security.polkit.extraConfig = ''
      polkit.addRule(function(action, subject) {
        if (action.id == "org.freedesktop.systemd1.manage-units"
            && ${builtins.toJSON units}.indexOf(action.lookup("unit")) >= 0
            && subject.user == "${consts.username}") {
          return polkit.Result.YES;
        }
      });
    '';

    # $HOME is 0700, closed to the dynamic user even with ProtectHome=read-only, so only the keymap is bound in.
    systemd.services = lib.mapAttrs' (
      name: _:
      lib.nameValuePair "kanata-${name}" {
        serviceConfig = {
          ProtectHome = lib.mkForce "tmpfs";
          BindReadOnlyPaths = [ keymapDir ];
          # Started mid-coldplug, it never grabs keyboards udev hadn't finished, nor finds its own output node.
          ExecStartPre = "-+${config.systemd.package}/bin/udevadm settle --timeout=30";
          Restart = "on-failure";
          RestartSec = 1;
        };
      }
    ) instances;
  };
}
