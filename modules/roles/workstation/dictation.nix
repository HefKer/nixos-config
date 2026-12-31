{
  config,
  lib,
  pkgs,
  consts,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  voxtype = pkgs.callPackage ../../../pkgs/voxtype-take-audio {
    voxtype = pkgs.voxtype.override { vulkanSupport = true; };
  };
  modifiersUp = pkgs.callPackage ../../../pkgs/modifiers-up { };
  # The config's [output.post_process] command: the local utility model fixes misheard words, and refines takes the refine bind marked.
  voxtypeClean = pkgs.callPackage ../../../pkgs/voxtype-clean {
    dms = config.programs.dux-shell.package;
  };
  # The config's post_output_command, on every host: without local AI it copies the typed text alone.
  voxtypeCopy = pkgs.writeShellScriptBin "voxtype-copy" "exec ${lib.getExe voxtypeClean} copy";
  voxtypeCallMute = pkgs.callPackage ../../../pkgs/voxtype-call-mute { inherit voxtype; };
  # voxtype uses dotoolc only while a dotoold reads this pipe, else spawns dotool per dictation.
  dotoolPipe = "%t/dotool-pipe";
  takesDir = "%S/voxtype/takes";
  model = (pkgs.callPackage ../../../pkgs/voxtype-models.nix { })."small.en";
  voxtypeDictate = pkgs.callPackage ../../../pkgs/voxtype-dictate {
    inherit voxtype;
    dms = config.programs.dux-shell.package;
  };
in
{
  config = lib.mkIf cfg.enable {
    # voxtype-compare stays a flake package, so its models (~6 GB) reach the store only when it runs.
    environment.systemPackages = [
      voxtype
      (pkgs.callPackage ../../../pkgs/voxtype-sample { })
      voxtypeClean
      # niri's Mod+' runs it in place of voxtype record toggle.
      voxtypeDictate
      # niri's Mod+Ctrl+' runs it: a take whose text runs a command from dots/voxtype commands.toml.
      (pkgs.callPackage ../../../pkgs/voxtype-command {
        inherit voxtype;
        voxtype-dictate = voxtypeDictate;
        dms = config.programs.dux-shell.package;
      })
    ];

    # The daemon finds models only by name in its data dir; --model takes a path for `transcribe` alone.
    home-manager.users.${consts.username}.xdg.dataFile."voxtype/models/ggml-small.en.bin".source =
      model;

    # dotool types through a uinput device; kanata-other must exclude it (input.nix).
    hardware.uinput.enable = true;
    users.users.${consts.username}.extraGroups = [ "uinput" ];

    # Palworld's mod menu presses its keys through it too (dots/scripts/game-send).
    systemd.user.services.dotoold = {
      description = "dotool daemon that voxtype types through";
      wantedBy = [ "graphical-session.target" ];
      partOf = [ "graphical-session.target" ];
      after = [ "graphical-session.target" ];
      environment.DOTOOL_PIPE = dotoolPipe;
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
      environment = {
        DOTOOL_PIPE = dotoolPipe;
        VOXTYPE_TAKE_AUDIO_DIR = takesDir;
        # Refined dictation (HefKer/nixos-issues#348): bind refines only takes the refine bind marks, auto also checks every long take, off turns refining off.
        VOXTYPE_REFINE = "bind";
        # auto's checker: jev, or local for the utility model.
        VOXTYPE_REFINE_CHECKER = "jev";
        # Agent context (HefKer/nixos-issues#360): the focused Claude pane's last prompt and reply, for the local model only. refine gives it to the rewrite, on also to the word-fix cleanup, off to neither.
        VOXTYPE_AGENT_CONTEXT = "off";
      };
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
      # The config's pre_output_command, which holds typing until Mod from the stopping bind is up, post_output_command and post_process command; voxtype runs hooks through sh.
      path = [
        pkgs.bash
        modifiersUp
        voxtypeCopy
      ]
      # Without the local model the command would only fail; sh's 127 makes voxtype type Whisper's text all the same.
      ++ lib.optional cfg.local-ai.enable voxtypeClean;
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

    systemd.user.services.voxtype-log = {
      description = "Log each voxtype transcription for review";
      wantedBy = [ "graphical-session.target" ];
      partOf = [ "graphical-session.target" ];
      after = [ "graphical-session.target" ];
      path = [ config.systemd.package ];
      serviceConfig = {
        ExecStart = lib.getExe (pkgs.callPackage ../../../pkgs/voxtype-log { });
        UMask = "0077";
        Restart = "always";
        RestartSec = 5;
      };
    };

    # Ages out day files, take audio and samples by mtime alone, so reading them doesn't extend them.
    systemd.user.tmpfiles.users.${consts.username}.rules = [
      "d %S/voxtype/dictations 0700 - - m:30d"
      "d ${takesDir} 0700 - - m:30d"
      "d %S/voxtype/samples 0700 - - m:30d"
    ];

    # Calls take the soundboard mic, voxtype and the Claude app the real mic, so muting the mic's path into the soundboard keeps dictation out of a call.
    systemd.user.services.voxtype-call-mute = {
      description = "Mute the mic into the soundboard mic while dictating";
      wantedBy = [ "graphical-session.target" ];
      partOf = [ "graphical-session.target" ];
      after = [
        "graphical-session.target"
        "pipewire.service"
        "voxtype.service"
      ];
      serviceConfig = {
        # 660s: max_duration_secs (600, dots/voxtype config.toml) plus a minute to transcribe, after which a hung daemon, or Claude still holding the mic, stops muting the call.
        ExecStart = "${lib.getExe voxtypeCallMute} watch 660";
        # The script restores on its own only when a follower ends; a stop or kill skips that.
        ExecStopPost = "-${lib.getExe voxtypeCallMute} restore";
        Restart = "always";
        RestartSec = 2;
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
