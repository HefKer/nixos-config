{
  callPackage,
  jq,
  lib,
  libnotify,
  pipewire,
  sound-theme-freedesktop,
  wireplumber,
  writeShellApplication,
}:
writeShellApplication {
  name = "audio-next";
  runtimeInputs = [
    jq
    libnotify
    pipewire
    wireplumber
    (callPackage ../repeat { })
  ];
  text = ''
    chime=${lib.escapeShellArg "${sound-theme-freedesktop}/share/sounds/freedesktop/stereo/audio-volume-change.oga"}
  ''
  + builtins.readFile ./audio-next.sh;
}
