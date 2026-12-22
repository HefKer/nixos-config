{
  callPackage,
  coreutils,
  gnused,
  jq,
  lib,
  python3Packages,
  whisper-cpp-vulkan,
  writeShellApplication,
  yt-dlp,
  # null leaves Whisper out: every transcript is then YouTube's captions.
  model ? (callPackage ../voxtype-models.nix { })."large-v3-turbo",
  youtube-transcript-api ? python3Packages.youtube-transcript-api,
}:
writeShellApplication {
  name = "yt-transcript";
  runtimeInputs = [
    coreutils
    gnused
    jq
    youtube-transcript-api
  ]
  ++ lib.optionals (model != null) [
    whisper-cpp-vulkan
    yt-dlp
  ];
  runtimeEnv.YT_TRANSCRIPT_MODEL = if model == null then "" else model;
  text = builtins.readFile ./yt-transcript.sh;
}
