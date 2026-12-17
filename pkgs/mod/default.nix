{
  dir,
  callPackage,
  coreutils,
  curl,
  gnugrep,
  gnused,
  gnutar,
  jq,
  nix,
  steamcmd,
  writeShellApplication,
}:
writeShellApplication {
  name = "mod";
  runtimeInputs = [
    coreutils
    curl
    gnugrep
    gnused
    gnutar
    jq
    nix
    steamcmd
  ];
  # GraphQL queries are single-quoted on purpose: their $variables are GraphQL's, not the shell's.
  excludeShellChecks = [ "SC2016" ];
  text = ''
    MOD_DIR=''${MOD_DIR:-${dir}}
  ''
  + builtins.readFile ./mod.sh;
  # A mod list turns each entry `mod fetch` prints into its store path with this.
  passthru.file = callPackage ./file.nix { };
}
