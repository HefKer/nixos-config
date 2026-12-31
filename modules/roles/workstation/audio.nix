{
  config,
  consts,
  lib,
  pkgs,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  micVoice = pkgs.callPackage ../../../pkgs/mic-voice { };
  voiceGraph = micVoice.graph "gain:Out";
  pw = config.services.pipewire;
  # Store hashes are cut out, so a mere rebuild of a plugin doesn't count as new settings.
  settings = lib.concatStrings (
    lib.filter lib.isString (
      builtins.split "/nix/store/[a-z0-9]{32}-" (
        builtins.unsafeDiscardStringContext (
          builtins.toJSON [
            pw.extraConfig.pipewire
            pw.extraConfig.pipewire-pulse
            pw.wireplumber.extraConfig
          ]
        )
      )
    )
  );
in
{
  config = lib.mkIf cfg.enable {
    services = {
      pulseaudio.enable = false;
      pipewire = {
        enable = true;
        alsa.enable = true;
        alsa.support32Bit = true;
        pulse.enable = true;
        # Pulse clients, nearly every game (Proton, SDL), get 21 ms buffers, since the 5.3 ms default popped in Cyberpunk at 280 fps; osu!stable keeps 5.3 ms.
        extraConfig.pipewire-pulse."90-min-latency" = {
          "pulse.properties" = {
            "pulse.min.req" = "1024/48000";
            "pulse.min.quantum" = "1024/48000";
          };
          "pulse.rules" = [
            {
              matches = [ { "application.name" = "osu!"; } ];
              actions.update-props = {
                "pulse.min.req" = "256/48000";
                "pulse.min.quantum" = "256/48000";
              };
            }
          ];
        };
        # "Phone speaker" output streams to Roc Droid's receiver on the phone over Tailscale (direct on the LAN; Roc Droid has no control port); with the receiver off its UDP packets just go nowhere. priority.session 0 keeps WirePlumber from defaulting to it.
        extraConfig.pipewire."90-roc-sink"."context.modules" = [
          {
            name = "libpipewire-module-roc-sink";
            args = {
              "remote.ip" = consts.phoneTailnetIp;
              "fec.code" = "rs8m";
              "remote.source.port" = 10001;
              "remote.repair.port" = 10002;
              "sink.name" = "phone-speaker";
              "sink.props" = {
                "node.name" = "phone-speaker";
                "node.description" = "Phone speaker";
                "priority.session" = 0;
              };
            };
          }
        ];
        # sound-pick plays into soundboard-in beside a copy of the mic; priority.session 0 keeps WirePlumber from defaulting to either.
        extraConfig.pipewire."90-soundboard"."context.modules" = [
          {
            name = "libpipewire-module-loopback";
            args = {
              "node.description" = "Soundboard mic";
              "capture.props" = {
                "node.name" = "soundboard-in";
                "media.class" = "Audio/Sink";
                "audio.position" = [
                  "FL"
                  "FR"
                ];
                "priority.session" = 0;
              };
              "playback.props" = {
                "node.name" = "soundboard-mic";
                "media.class" = "Audio/Source";
                "audio.position" = [
                  "FL"
                  "FR"
                ];
                "priority.session" = 0;
              };
            };
          }
          {
            # DeepFilterNet then gain on the mic alone, so voice chat's noise filter can be off and stop eating the sounds; then the mic voices (pkgs/mic-voice), picked by mixer gains.
            name = "libpipewire-module-filter-chain";
            args = {
              "node.description" = "Mic into soundboard";
              "media.name" = "Mic into soundboard";
              "filter.graph" = {
                nodes = [
                  {
                    type = "ladspa";
                    name = "denoise";
                    plugin = "${pkgs.deepfilternet}/lib/ladspa/libdeep_filter_ladspa.so";
                    label = "deep_filter_mono";
                    # How far noise is pushed down; 100 removes it outright, lower sounds more natural.
                    control."Attenuation Limit (dB)" = 100.0;
                  }
                  {
                    type = "builtin";
                    name = "gain";
                    label = "linear";
                    # Output = input x Mult; 4.0 is +12 dB, set so friends no longer boost the mic (and the sounds with it) by 200%.
                    control.Mult = 4.0;
                  }
                ]
                ++ voiceGraph.nodes;
                links = [
                  {
                    output = "denoise:Audio Out";
                    input = "gain:In";
                  }
                ]
                ++ voiceGraph.links;
                inputs = [ "denoise:Audio In" ];
                outputs = [ voiceGraph.output ];
              };
              # Passive, so the real mic stays suspended until something records the soundboard mic.
              "capture.props" = {
                "audio.rate" = 48000;
                "node.name" = "soundboard-pass";
                "node.passive" = true;
                "stream.capture.sink" = false;
              };
              "playback.props" = {
                "node.name" = "soundboard-pass.out";
                "node.passive" = true;
                # voxtype-call-mute mutes this stream while dictating, and the bar's micStatus widget shows its mute; unsaved by WirePlumber, a mute left by a crash ends with the session.
                "state.restore-props" = false;
                "audio.rate" = 48000;
                "target.object" = "soundboard-in";
                "node.dont-reconnect" = true;
              };
            };
          }
        ];
      };
    };

    # Apps lose their sound when PipeWire restarts, and nixpkgs bumps change its unit nearly every time, so a switch leaves it running; `restart-app audio` or the next login starts the new one.
    systemd.user.services = {
      pipewire = {
        restartIfChanged = false;
        # What it started with, for audio-pending to compare; the leading - keeps a failed write from stopping the audio.
        serviceConfig.ExecStartPre = "-${pkgs.coreutils}/bin/install -m644 /etc/pipewire-build %t/pipewire-build";
      };
      pipewire-pulse.restartIfChanged = false;
      wireplumber.restartIfChanged = false;
    };
    environment.etc."pipewire-build".text = ''
      version ${pw.package.version}/${pw.wireplumber.package.version}
      settings ${builtins.hashString "sha256" settings}
    '';

    # mic-voice, for the desktop leader's m v / m V and the bar's mic widget.
    environment.systemPackages = [ micVoice ];

    security.rtkit.enable = true;
  };
}
