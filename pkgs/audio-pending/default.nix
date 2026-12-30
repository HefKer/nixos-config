{
  coreutils,
  gnugrep,
  gnused,
  writeShellApplication,
}:
writeShellApplication {
  name = "audio-pending";
  runtimeInputs = [
    coreutils
    gnugrep
    gnused
  ];
  text = ''
    # Prints what the running PipeWire started without: a new "version", new "settings" or both. Prints nothing when it is current, or when it started before stamps existed.
    now=''${AUDIO_BUILD:-/etc/pipewire-build}
    started=''${XDG_RUNTIME_DIR:?}/pipewire-build
    [ -r "$now" ] && [ -r "$started" ] || exit 0
    changed=()
    while read -r part value; do
      grep -qxF "$part $value" "$started" || changed+=("$part")
    done <"$now"
    echo "''${changed[*]}" | sed '/^$/d; s/ / and /'
  '';
}
