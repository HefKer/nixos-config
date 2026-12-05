{ voxtype }:
voxtype.overrideAttrs (old: {
  # voxtype keeps audio only in meeting mode; this writes each transcribed take's Whisper input to $VOXTYPE_TAKE_AUDIO_DIR and logs "Take audio: <path>" for voxtype-log.
  patches = (old.patches or [ ]) ++ [ ./keep-take-audio.patch ];
})
