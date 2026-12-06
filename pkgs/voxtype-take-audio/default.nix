{ voxtype }:
voxtype.overrideAttrs (old: {
  patches = (old.patches or [ ]) ++ [
    # voxtype keeps audio only in meeting mode. voxtype-log pairs the "Take audio:" line with the next "Transcribed:"; eager takes have no whole buffer, so keep none.
    ./keep-take-audio.patch
    # $VOXTYPE_OUTPUT_TEXT for post_output_command, unset on its runs after cancels and --file takes; a streaming engine would leave only the last segment in it.
    ./post-output-text.patch
    # The post_process command's answer at INFO, as "Post-processed result:", so voxtype-log can log it beside the raw text.
    ./post-process-result.patch
  ];
})
