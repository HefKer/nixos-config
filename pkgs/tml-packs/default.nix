{
  coreutils,
  gnugrep,
  jq,
  procps,
  steamcmd,
  util-linux,
  writeShellApplication,
}:
writeShellApplication {
  name = "tml-packs";
  runtimeInputs = [
    coreutils
    gnugrep
    jq
    procps
    (steamcmd.override { steamRoot = "$HOME/.local/share/tml-workshop/steamcmd"; })
    util-linux
  ];
  text = builtins.readFile ./tml-packs.sh;
}
