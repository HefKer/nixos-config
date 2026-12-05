{ voxtype }:
voxtype.overrideAttrs (old: {
  # voxtype keeps audio only in meeting mode. voxtype-log pairs the "Take audio:" line with the next "Transcribed:"; eager takes have no whole buffer, so keep none.
  patches = (old.patches or [ ]) ++ [ ./keep-take-audio.patch ];
})
