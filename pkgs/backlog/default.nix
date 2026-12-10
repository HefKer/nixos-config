{
  callPackage,
  coreutils,
  findutils,
  fuzzel,
  gawk,
  gh,
  gnugrep,
  jq,
  libnotify,
  niri,
  util-linux,
  wezterm,
  writeShellApplication,
  yq-go,
}:
writeShellApplication {
  name = "backlog";
  runtimeInputs = [
    coreutils
    findutils
    fuzzel
    gawk
    gh
    gnugrep
    jq
    libnotify
    niri
    (callPackage ../repeat { })
    util-linux
    # The capture window; nvim comes from PATH, so it runs with the user's config.
    wezterm
    yq-go
  ];
  text = builtins.readFile ./backlog.sh;
}
