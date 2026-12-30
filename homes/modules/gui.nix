{ pkgs, ... }:
{
  # GUI home-manager config for workstation hosts.

  gtk = {
    enable = true;
    colorScheme = "dark";
    # A name with no installed theme blanks every icon; DMS's tray gets it via QS_ICON_THEME.
    iconTheme = {
      package = pkgs.papirus-icon-theme;
      name = "Papirus-Dark";
    };
  };

  # No minimize, maximize or close in apps that draw their own title bar: niri's binds do that.
  dconf.settings."org/gnome/desktop/wm/preferences".button-layout = ":";
}
