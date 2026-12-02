{
  socat,
  symlinkJoin,
  writeShellApplication,
  writers,
}:
let
  # Runs per connection as the socket's sandboxed service, the only part with keyboard access.
  wait = writers.writePython3Bin "modifiers-up-wait" { } (builtins.readFile ./modifiers-up-wait.py);

  client = writeShellApplication {
    name = "modifiers-up";
    runtimeInputs = [ socat ];
    text = ''
      answer=$(socat -u UNIX-CONNECT:/run/modifiers-up.sock STDOUT) || {
        echo "modifiers-up: no answer from /run/modifiers-up.sock" >&2
        exit 1
      }
      case $answer in
        up) ;;
        blind) echo "modifiers-up: no keyboard readable, typing unguarded" >&2; exit 1 ;;
        *) echo "modifiers-up: a modifier is still held" >&2; exit 1 ;;
      esac
    '';
  };
in
symlinkJoin {
  name = "modifiers-up";
  paths = [
    client
    wait
  ];
  meta.mainProgram = "modifiers-up";
}
