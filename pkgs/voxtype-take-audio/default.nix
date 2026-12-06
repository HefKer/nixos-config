{ voxtype }:
voxtype.overrideAttrs (old: {
  patches = (old.patches or [ ]) ++ [
    # voxtype keeps audio only in meeting mode. voxtype-log pairs the "Take audio:" line with the next "Transcribed:"; eager takes have no whole buffer, so keep none.
    ./keep-take-audio.patch
    # post_output_command gets no text, and also runs on cancels and --file takes; this sets $VOXTYPE_OUTPUT_TEXT to the text sent to the typing chain, on the hook run after that chain alone.
    ./post-output-text.patch
  ];
})
