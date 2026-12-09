{
  callPackage,
  fuzzel,
  jq,
  lib,
  libnotify,
  pipewire,
  sound-theme-freedesktop,
  wireplumber,
  writeShellApplication,
}:
writeShellApplication {
  name = "audio-pick";
  runtimeInputs = [
    fuzzel
    jq
    libnotify
    pipewire
    wireplumber
    (callPackage ../repeat { })
  ];
  text = ''
    # A second long: an idle sink wakes from suspend first, which swallowed a short blip whole.
    chime=${lib.escapeShellArg "${sound-theme-freedesktop}/share/sounds/freedesktop/stereo/complete.oga"}
  ''
  + builtins.readFile ./audio-pick.sh;
}
