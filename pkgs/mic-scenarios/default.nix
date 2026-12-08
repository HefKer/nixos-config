{
  coreutils,
  gawk,
  gnugrep,
  gnused,
  jq,
  pipewire,
  sox,
  writeShellApplication,
  scenarios ? ./scenarios.txt,
  # voxtype-sample's read-aloud list, so both score models on the same words.
  sentences ? ../voxtype-sample/sentences.txt,
  # The MOTU M2's input 1 as ALSA gives it, upstream of the soundboard filter chain.
  node ? "alsa_input.usb-MOTU_M2_M2MT15A38F-00.HiFi__Mic1__source",
}:
writeShellApplication {
  name = "mic-scenarios";
  runtimeInputs = [
    coreutils
    gawk
    gnugrep
    gnused
    jq
    pipewire
    sox
  ];
  runtimeEnv = {
    MIC_SCENARIOS_FILE = "${scenarios}";
    MIC_SCENARIOS_SENTENCES = "${sentences}";
    MIC_SCENARIOS_NODE = node;
  };
  text = builtins.readFile ./mic-scenarios.sh;
}
