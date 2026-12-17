{
  dir,
  keyFile,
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
    NEXUS_API_KEY_FILE=''${NEXUS_API_KEY_FILE:-${keyFile}}
  ''
  + builtins.readFile ./mod.sh;
  passthru.file = callPackage ./file.nix { };
}
