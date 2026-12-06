{
  coreutils,
  libnotify,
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
    libnotify
    gnugrep
    jq
    procps
    steamcmd
    util-linux
  ];
  text = builtins.readFile ./tml-packs.sh;
}
