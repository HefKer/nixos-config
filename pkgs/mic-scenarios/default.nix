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
  # The interface's own input node, which the host that owns it names.
  node,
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
