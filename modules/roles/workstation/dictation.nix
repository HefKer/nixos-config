{
  config,
  lib,
  pkgs,
  consts,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  voxtype = pkgs.voxtype.override { vulkanSupport = true; };
  modifiersUp = pkgs.callPackage ../../../pkgs/modifiers-up { };
  model = pkgs.fetchurl {
    url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-small.en.bin";
    hash = "sha256-xhONbVjsyDIgl+D5h8MvG+i7ChhTKj+I9zTRu/nEHl0=";
  };
in
{
  config = lib.mkIf cfg.enable {
    environment.systemPackages = [ voxtype ];

    # The daemon finds models only by name in its data dir; --model takes a path for `transcribe` alone.
    home-manager.users.${consts.username}.xdg.dataFile."voxtype/models/ggml-small.en.bin".source =
      model;

    # dotool types through a uinput device; kanata-other must exclude it (input.nix).
    hardware.uinput.enable = true;
    users.users.${consts.username}.extraGroups = [ "uinput" ];

    # Keeps one uinput keyboard alive, so voxtype's dotoolc skips the ~0.7s device setup per dictation.
    systemd.user.services.dotoold = {
      description = "dotool daemon that voxtype types through";
      wantedBy = [ "graphical-session.target" ];
      partOf = [ "graphical-session.target" ];
      after = [ "graphical-session.target" ];
      environment.DOTOOL_PIPE = "%t/dotool-pipe";
      serviceConfig = {
        ExecStart = lib.getExe' pkgs.dotool "dotoold";
        # Its SIGTERM trap exits 143, which would mark every stop as failed.
        SuccessExitStatus = 143;
        Restart = "on-failure";
        RestartSec = 2;
      };
      # dotoold's exit trap runs pkill.
      path = [ pkgs.procps ];
    };

    systemd.user.services.voxtype = {
      description = "Local speech-to-text daemon behind voxtype record";
      wantedBy = [ "graphical-session.target" ];
      wants = [ "dotoold.service" ];
      # voxtype uses dotoolc only while a dotoold reads this pipe, else spawns dotool per dictation.
      environment.DOTOOL_PIPE = "%t/dotool-pipe";
      partOf = [
        "graphical-session.target"
        "pipewire.service"
      ];
      after = [
        "graphical-session.target"
        "pipewire.service"
      ];
      serviceConfig = {
        ExecStart = lib.escapeShellArgs [
          (lib.getExe voxtype)
          "daemon"
        ];
        Restart = "on-failure";
        RestartSec = 2;
      };
      # The config's pre_output_command, which holds typing until Mod from the stopping bind is up; voxtype runs hooks through sh.
      path = [
        pkgs.bash
        modifiersUp
      ];
    };

    # Answers whether modifiers are up without giving the user the input group, which reads every keystroke.
    systemd.sockets.modifiers-up = {
      description = "Wait for modifier keys to be released";
      wantedBy = [ "sockets.target" ];
      socketConfig = {
        ListenStream = "/run/modifiers-up.sock";
        Accept = true;
        SocketUser = consts.username;
        SocketMode = "0600";
      };
    };

    systemd.services."modifiers-up@" = {
      description = "Wait for modifier keys to be released";
      serviceConfig = {
        ExecStart = lib.getExe' modifiersUp "modifiers-up-wait";
        StandardInput = "socket";
        StandardOutput = "socket";
        StandardError = "journal";
        DynamicUser = true;
        SupplementaryGroups = [ "input" ];
        DevicePolicy = "closed";
        DeviceAllow = [ "char-input r" ];
        RuntimeMaxSec = 60;
        CapabilityBoundingSet = "";
        NoNewPrivileges = true;
        PrivateNetwork = true;
        RestrictAddressFamilies = "none";
        ProtectSystem = "strict";
        ProtectHome = true;
        ProtectKernelTunables = true;
        ProtectKernelModules = true;
        ProtectKernelLogs = true;
        ProtectControlGroups = true;
        ProtectClock = true;
        ProtectHostname = true;
        ProtectProc = "invisible";
        ProcSubset = "pid";
        LockPersonality = true;
        MemoryDenyWriteExecute = true;
        RestrictNamespaces = true;
        RestrictRealtime = true;
        SystemCallArchitectures = "native";
        SystemCallFilter = [ "@system-service" ];
        UMask = "0077";
      };
    };

    systemd.user.services.voxtype-toast = {
      description = "DMS toast while voxtype records";
      wantedBy = [ "graphical-session.target" ];
      partOf = [ "graphical-session.target" ];
      after = [
        "graphical-session.target"
        "voxtype.service"
      ];
      serviceConfig = {
        ExecStart = lib.getExe (
          pkgs.callPackage ../../../pkgs/voxtype-toast {
            inherit voxtype;
            dms = config.programs.dux-shell.package;
          }
        );
        Restart = "always";
        RestartSec = 2;
      };
    };
  };
}
