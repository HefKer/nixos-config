{
  games,
  lib,
  writeShellApplication,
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
in
writeShellApplication {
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
}
