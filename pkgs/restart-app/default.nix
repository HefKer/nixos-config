{
  callPackage,
  coreutils,
  fuzzel,
  gawk,
  gnugrep,
  gnused,
  gtk3,
  jq,
  libnotify,
  niri,
  systemd,
  writeShellApplication,
  audio-pending ? callPackage ../audio-pending { },
  repeat ? callPackage ../repeat { },
  stale-apps ? callPackage ../stale-apps { },
}:
writeShellApplication {
  name = "restart-app";
  runtimeInputs = [
    audio-pending
    coreutils
    fuzzel
    gawk
    gnugrep
    gnused
    jq
    libnotify
    niri
    repeat
    stale-apps
    systemd
  ];
  # niri starts the app, so the launcher goes by full path.
  text = builtins.replaceStrings [ "gtk-launch" ] [ "${gtk3}/bin/gtk-launch" ] (
    builtins.readFile ./restart-app.sh
  );
}
