{ inputs, lib, ... }:

{
  # nixos-version --configuration-revision names the commit the running system was built from; -dirty when uncommitted.
  system.configurationRevision = inputs.self.rev or inputs.self.dirtyRev or null;

  # null removes the alias entirely; "" would still shadow the binary.
  environment.shellAliases.ls = lib.mkForce null;

  # Neither TERMINFO nor TERMINFO_DIRS is kept (user-writable paths); root's ncurses reads /etc/terminfo, root-owned.
  security.sudo.keepTerminfo = false;
  # passwd_timeout=0: `nixos-rebuild --sudo` may ask again after a long build, and that prompt must outlive your absence.
  security.sudo.extraConfig = ''
    Defaults env_keep += "TERM COLORTERM"
    Defaults passwd_timeout=0
  '';

  nix = {
    settings = {
      experimental-features = [
        "nix-command"
        "flakes"
      ];

      # Prebuilt nix-gaming (proton-osu/umu) and llm-agents tools; `extra-` appends to cache.nixos.org.
      extra-substituters = [
        "https://nix-gaming.cachix.org"
        "https://cache.numtide.com"
      ];
      extra-trusted-public-keys = [
        "nix-gaming.cachix.org-1:nbjlureqMbRAxR1gJ/f3hxemL9svXaZF/Ees8vCUUs4="
        "niks3.numtide.com-1:DTx8wZduET09hRmMtKdQDxNNthLQETkc/yaX7M4qK0g="
      ];
    };

    gc = {
      automatic = true;
      dates = "daily";
      options = "--delete-older-than 7d";
    };

    optimise.automatic = true;
  };
}
