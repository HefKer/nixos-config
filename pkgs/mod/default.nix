{
  dir,
  keyFile,
  lists,
  picks,
  callPackage,
  coreutils,
  curl,
  fetchurl,
  gnugrep,
  gnused,
  gnutar,
  jq,
  lib,
  nix,
  path,
  steamcmd,
  symlinkJoin,
  writeShellApplication,
  writeTextDir,
  writers,
}:
let
  # Valve's own copy, from its public Source SDK.
  steamApi = fetchurl {
    url = "https://raw.githubusercontent.com/ValveSoftware/source-sdk-2013/0759e2e8e179d5352d81d0d4aaded72c1704b7a9/src/lib/public/linux64/libsteam_api.so";
    hash = "sha256-wMw9KALl8kY7+gBGxB0vZaYzW6ru+7psfb1WgdXKfEY=";
  };
  script = writeShellApplication {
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
      (writers.writePython3Bin "steam-item" { } (builtins.readFile ./steam-item.py))
    ];
    # GraphQL queries are single-quoted on purpose: their $variables are GraphQL's, not the shell's.
    excludeShellChecks = [ "SC2016" ];
    text = ''
      MOD_DIR=''${MOD_DIR:-${dir}}
      NEXUS_API_KEY_FILE=''${NEXUS_API_KEY_FILE:-${keyFile}}
      MOD_LISTS=''${MOD_LISTS:-${lists}}
      STEAM_API=${steamApi}
      NIXPKGS_LIB=${
        builtins.path {
          name = "nixpkgs-lib";
          path = path + "/lib";
        }
      }
    ''
    + builtins.readFile ./mod.sh;
  };
  completions = writeTextDir "share/fish/vendor_completions.d/mod.fish" (
    ''
      # fetch also takes a local file or directory, so only the rest go without files.
      complete -c mod -n 'not __fish_seen_subcommand_from fetch' -f
      complete -c mod -n __fish_use_subcommand -a fetch -d 'Archive a mod file and print its Nix entry'
      complete -c mod -n __fish_use_subcommand -a restore -d 'Re-add every archived file to the Nix store'
      complete -c mod -n __fish_use_subcommand -a list -d 'List the archived files'
      complete -c mod -n __fish_use_subcommand -a search -d 'Find Nexus and Workshop mods by name'
      complete -c mod -n __fish_use_subcommand -a info -d "Show a mod's version, files and description"
      complete -c mod -n __fish_use_subcommand -a outdated -d 'Say which mod list entries have a newer file'
      complete -c mod -n __fish_use_subcommand -a labels -d "Show each selection's mods and their test marks"
      complete -c mod -n '__fish_seen_subcommand_from fetch' -l from -x -d 'Page a local file came from'
      complete -c mod -n '__fish_seen_subcommand_from fetch' -l name -x -d 'Name to archive it under'
      complete -c mod -n '__fish_seen_subcommand_from search' -l recent -d 'Newest first'
      complete -c mod -n '__fish_seen_subcommand_from outdated labels; and test (count (commandline -opc)) = 2' -a '${toString (lib.attrNames picks)}'
    ''
    + lib.concatStrings (
      lib.mapAttrsToList (list: pick: ''
        complete -c mod -n '__fish_seen_subcommand_from labels; and test (count (commandline -opc)) = 3; and test (commandline -opc)[3] = ${list}' -a '${toString pick.selections}'
      '') picks
    )
  );
in
symlinkJoin {
  name = "mod";
  paths = [
    script
    completions
  ];
  meta.mainProgram = "mod";
  passthru.file = callPackage ./file.nix { };
}
