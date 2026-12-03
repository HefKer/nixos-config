{ dotfilesRoot, pkgs, ... }:
{
  # The Go palette's lister and goer, for the shell launcher's goPalette plugin; its hand-kept destinations are a dotfile.
  home.packages = [
    (pkgs.callPackage ../../pkgs/go-palette { scripts = "${dotfilesRoot}/scripts"; })
  ];
}
