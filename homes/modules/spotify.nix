{
  inputs,
  pkgs,
  ...
}:
let
  spicePkgs = inputs.spicetify-nix.legacyPackages.${pkgs.stdenv.hostPlatform.system};
in
{
  imports = [ inputs.spicetify-nix.homeManagerModules.spicetify ];

  # The full client, for browsing; it installs spotify itself.
  programs.spicetify = {
    enable = true;
    wayland = true;
    theme = spicePkgs.themes.text;
    colorScheme = "EverforestDarkHard";
    enabledExtensions = with spicePkgs.extensions; [
      keyboardShortcut
      shuffle
      # No beautifulLyrics: its loader fetches extensions.socalifornian.live, now NXDOMAIN, and stacks a 1s retry loop every 15 min, flooding DNS (HefKer/nixos-issues#130).
      wikify
      madeForYouShortcut
      aiBandBlocker
      copyLyrics
      history
      playNext
      showQueueDuration
      volumePercentage
      lastfm
      sortPlay
      songStats
      fullAlbumDate
      {
        name = "spicetify-personal-song-stats.js";
        src = pkgs.fetchFromGitHub {
          owner = "rollecode";
          repo = "spicetify-personal-song-stats";
          rev = "1ab6c40b48b59e4df83fe9bda1160f6f74192aa7";
          hash = "sha256-A4/rmQX+SouUZ2wQUxEwz0QFEPhXb//b2PDezCN/jCM=";
        };
      }
      {
        name = "lastfmLoved.js";
        src = pkgs.fetchFromGitHub {
          owner = "rollecode";
          repo = "spicetify-lastfm-loved";
          rev = "004cd8d7ca9768f62a81af7800258d615208f5eb";
          hash = "sha256-Rqxi/AFcx7v4C+qoGSAoFwu4QDmj89Ew37P5i1oDbHU=";
        };
      }
    ];
    enabledSnippets = with spicePkgs.snippets; [
      hideWhatsNewButton
      hideAudiobooksButton
      hidePodcastButton
    ];
    enabledCustomApps = with spicePkgs.apps; [
      # For browsing only: what it installs lives in Spotify's localStorage; keepers move to enabledExtensions.
      marketplace
      historyInSidebar
      betterLibrary
    ];
  };
}
