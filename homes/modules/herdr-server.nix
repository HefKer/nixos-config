{
  config,
  inputs,
  pkgs,
  ...
}:
let
  herdr = inputs.llm-agents.packages.${pkgs.stdenv.hostPlatform.system}.herdr;
  herdrDir = "${config.xdg.configHome}/herdr";
  serve = pkgs.writeShellScript "herdr-serve" ''
    [ "$1" = default ] || export HERDR_SESSION="$1"
    exec ${herdr}/bin/herdr server
  '';
  # Shadows the system's herdr, being earlier on PATH; every form but attaching passes straight through.
  wrapper = pkgs.writeShellApplication {
    name = "herdr";
    runtimeInputs = [ pkgs.systemd ];
    text = ''
      session=''${HERDR_SESSION:-default}
      case "$#:''${1:-}:''${2:-}" in
        0::) ;;
        2:--session:*) session=$2 ;;
        3:session:attach) session=$3 ;;
        *) exec ${herdr}/bin/herdr "$@" ;;
      esac
      if [ "$session" = default ]; then
        sock=${herdrDir}/herdr.sock
      else
        sock=${herdrDir}/sessions/$session/herdr.sock
      fi
      # A live socket is a running server, whoever started it; starting the unit beside it would make a second.
      if [ ! -S "$sock" ] && systemctl --user start "herdr-server@$(systemd-escape "$session").service" 2>/dev/null; then
        for _ in $(seq 50); do
          [ -S "$sock" ] && break
          sleep 0.1
        done
      fi
      exec ${herdr}/bin/herdr "$@"
    '';
  };
in
{
  home.packages = [ wrapper ];

  # Panes inherit the server's environment, so it comes from the user manager, never from the shell that attached first.
  systemd.user.services."herdr-server@" = {
    Unit = {
      Description = "herdr server for session %I";
      # Restarting it on a switch would kill every pane in the session.
      X-SwitchMethod = "keep-old";
    };
    Service = {
      ExecStart = "${serve} %I";
      Restart = "on-failure";
      RestartSec = 2;
    };
  };
}
