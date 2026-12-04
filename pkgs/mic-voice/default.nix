{
  callPackage,
  coreutils,
  fuzzel,
  jq,
  ladspaPlugins,
  lib,
  libnotify,
  pipewire,
  rubberband,
  tap-plugins,
  writeShellApplication,
  # The soundboard mic's voice filter chain (audio.nix): its capture node holds the mixer, its output stream is auditioned.
  node ? "soundboard-pass",
  output ? "soundboard-pass.out",
}:
let
  repeat = callPackage ../repeat { };

  builtin = label: control: {
    type = "builtin";
    inherit label control;
    inPort = "In";
    outPort = "Out";
  };
  ladspa = plugin: label: control: {
    type = "ladspa";
    inherit plugin label control;
    inPort = "Input";
    outPort = "Output";
  };
  voices = import ./voices.nix {
    inherit builtin ladspa;
    swh = "${ladspaPlugins}/lib/ladspa";
    tap = "${tap-plugins}/lib/ladspa";
    rubberband = "${rubberband}/lib/ladspa/ladspa-rubberband.so";
  };

  # Slot 0 is normal, the dry voice; slot k sits on mixer mix_(k/8) input k%8+1, as the builtin mixer has 8 inputs.
  names = [ "normal" ] ++ map (v: v.name) voices;
  mixers = (lib.length names + 7) / 8;
  mixer = k: "mix_${toString (k / 8)}";
  input = k: toString (lib.mod k 8 + 1);
  control = k: "${mixer k}:Gain ${input k}";

  # Every voice runs all the time as a branch off the input, and the mixer gains pick which one is heard; switching never relinks, so a recording stream never notices.
  graph =
    from:
    let
      nodeName = v: i: "${lib.replaceStrings [ "-" ] [ "_" ] v.name}_${toString i}";
      port =
        v: i: side:
        "${nodeName v i}:${(lib.elemAt v.chain i).${side}}";
      voiceOut = v: port v (lib.length v.chain - 1) "outPort";
      voiceLinks =
        v:
        lib.genList (i: {
          output = if i == 0 then from else port v (i - 1) "outPort";
          input = port v i "inPort";
        }) (lib.length v.chain);
    in
    {
      nodes =
        lib.concatMap (
          v:
          lib.imap0 (
            i: n:
            removeAttrs n [
              "inPort"
              "outPort"
            ]
            // {
              name = nodeName v i;
            }
          ) v.chain
        ) voices
        ++ lib.genList (j: {
          type = "builtin";
          name = "mix_${toString j}";
          label = "mixer";
          control = lib.listToAttrs (
            lib.genList (
              i: lib.nameValuePair "Gain ${toString (i + 1)}" (if j == 0 && i == 0 then 1.0 else 0.0)
            ) 8
          );
        }) mixers
        ++ lib.optional (mixers > 1) {
          type = "builtin";
          name = "mix";
          label = "mixer";
          control = lib.listToAttrs (
            lib.genList (j: lib.nameValuePair "Gain ${toString (j + 1)}" 1.0) mixers
          );
        };
      links =
        lib.concatMap voiceLinks voices
        ++ lib.imap0 (k: out: {
          output = out;
          input = "${mixer k}:In ${input k}";
        }) ([ from ] ++ map voiceOut voices)
        ++ lib.optionals (mixers > 1) (
          lib.genList (j: {
            output = "mix_${toString j}:Out";
            input = "mix:In ${toString (j + 1)}";
          }) mixers
        );
      output = if mixers > 1 then "mix:Out" else "mix_0:Out";
    };
in
assert lib.assertMsg (mixers <= 8) "mic-voice: at most 63 voices, one mixer of mixers deep";
writeShellApplication {
  name = "mic-voice";
  runtimeInputs = [
    coreutils
    fuzzel
    jq
    libnotify
    pipewire
    repeat
  ];
  text = ''
    node=${lib.escapeShellArg node}
    output=${lib.escapeShellArg output}
    voices=(${lib.escapeShellArgs names})
    controls=(${lib.escapeShellArgs (lib.genList control (lib.length names))})
  ''
  + builtins.readFile ./mic-voice.sh;
  passthru = {
    inherit graph;
    voices = names;
  };
}
