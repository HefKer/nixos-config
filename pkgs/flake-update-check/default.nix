{
  coreutils,
  dms,
  findutils,
  git,
  gnugrep,
  gnused,
  jq,
  nix,
  repo,
  util-linux,
  writeShellApplication,
}:
writeShellApplication {
  name = "flake-update-check";
  # trap and run call cleanup, hosts and build by name, which shellcheck can't see.
  excludeShellChecks = [ "SC2329" ];
  runtimeInputs = [
    coreutils
    dms
    findutils
    git
    gnugrep
    gnused
    jq
    nix
    util-linux
  ];
  runtimeEnv.FLAKE_UPDATE_CHECK_REPO = repo;
  text = builtins.replaceStrings [ "@lockDiff@" ] [ "${./lock-diff.jq}" ] (
    builtins.readFile ./flake-update-check.sh
  );
}
