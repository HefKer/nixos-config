{ pkgs, ... }:

{
  nixpkgs.config.allowUnfree = true;

  environment.systemPackages = with pkgs; [
    ripgrep
    fd
    wget # nix search wget to list installed pkgs
    lsof
    p7zip
    unrar
  ];

  programs = {
    vim.enable = true;
    git = {
      enable = true;
      lfs.enable = true;
    };
  };
}
