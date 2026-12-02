{
  coreutils,
  jq,
  pipewire,
  voxtype,
  wireplumber,
  writeShellApplication,
}:
writeShellApplication {
  name = "voxtype-call-mute";
  runtimeInputs = [
    coreutils
    jq
    pipewire
    voxtype
    wireplumber
  ];
  text = builtins.readFile ./voxtype-call-mute.sh;
}
