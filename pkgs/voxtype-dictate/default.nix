{
  dms,
  voxtype,
  wireplumber,
  writeShellApplication,
}:
writeShellApplication {
  name = "voxtype-dictate";
  runtimeInputs = [
    dms
    voxtype
    wireplumber
  ];
  text = ''
    # voxtype record toggle, its options passed on, except that a muted default source refuses to start a take; stopping one always goes through.
    if [ "$(voxtype status)" = idle ] && [[ $(wpctl get-volume @DEFAULT_AUDIO_SOURCE@) == *MUTED* ]]; then
      dms ipc call toast errorWith "Mic muted: not recording" "Unmute with Caps+c, then dictate again" "" voxtype >/dev/null
      exit 0
    fi
    exec voxtype record toggle "$@"
  '';
}
