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

    systemd.user.services.voxtype = {
      description = "Local speech-to-text daemon behind voxtype record";
      wantedBy = [ "graphical-session.target" ];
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
