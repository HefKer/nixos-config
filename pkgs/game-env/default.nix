{
  games,
  lib,
  python3Packages,
  symlinkJoin,
  writeShellApplication,
  writeText,
  writers,
}:
let
  caseFor =
    id:
    {
      env ? { },
      wrap ? [ ],
      ...
    }:
    lib.concatMapStrings (line: line + "\n") (
      [ "${lib.escapeShellArg id})" ]
      ++ lib.mapAttrsToList (k: v: "  export ${k}=${lib.escapeShellArg v}") env
      ++ lib.optional (wrap != [ ]) "  set -- ${lib.escapeShellArgs wrap} \"$@\""
      ++ [ "  ;;" ]
    );

  game-env = writeShellApplication {
    name = "game-env";
    text = ''
      if [ $# -eq 0 ]; then
        echo "usage: game-env %command%  (as a Steam launch option)" >&2
        exit 64
      fi
      case "''${SteamAppId:-''${STEAM_COMPAT_APP_ID:-}}" in
      ${lib.concatStrings (lib.mapAttrsToList caseFor games)}esac
      exec "$@"
    '';
  };

  apply = writers.writePython3Bin "game-env-apply-unwrapped" {
    libraries = [ python3Packages.vdf ];
    flakeIgnore = [ "E501" ];
  } (builtins.readFile ./game-env-apply.py);

  gamesJson = writeText "game-env-games.json" (
    builtins.toJSON (lib.mapAttrs (id: game: game.name or id) games)
  );

  game-env-apply = writeShellApplication {
    name = "game-env-apply";
    text = ''exec ${lib.getExe apply} ${gamesJson} "$@"'';
  };
in
symlinkJoin {
  name = "game-env";
  paths = [
    game-env
    game-env-apply
  ];
  meta.mainProgram = "game-env";
}
