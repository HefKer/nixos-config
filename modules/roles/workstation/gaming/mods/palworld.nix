# Mod list for Palworld (ADR 0016); entries are what `mod fetch` prints, plus side, type, requires and where they land.
{
  appId = "1623730";
  title = "Palworld";
  install = "Palworld";
  # v1.1 "Side by Side"; another installed buildid launches vanilla.
  build = "27199634";
  # UE4SS ships its loader as dwmapi.dll, which Wine would take from its builtins.
  app.dllOverrides.dwmapi = "n,b";
  # `Mods` too, for the game's own Mod Management files under settings below.
  roots = [
    "Pal"
    "Mods"
  ];

  # Mod settings, kept when a stale writable dir is cleared and backed up.
  settings = [
    "Pal/Binaries/Win64/ue4ss/UE4SS-settings.ini"
    "Pal/Binaries/Win64/ue4ss/Mods/*/config*"
    "Mods/PalModSettings.ini"
  ];
  # The game's own config, shared by every selection: backed up, since an uninstall deletes the prefix.
  config = [ "drive_c/users/steamuser/AppData/Local/Pal/Saved/Config/**" ];
  # Each selection keeps its own worlds.
  owned = [
    {
      "in" = "prefix";
      path = "drive_c/users/steamuser/AppData/Local/Pal/Saved/SaveGames";
      save = true;
    }
  ];

  default = "solo";
  selections =
    let
      types = [
        "visual"
        "performance"
        "qol"
        "fix"
        "content"
      ];
    in
    {
      # Solo or hosting: the world runs here, so server-side mods too.
      solo = {
        inherit types;
        sides = [
          "client"
          "shared"
          "server"
        ];
      };
      # Joining someone else's world.
      online = {
        inherit types;
        sides = [ "client" ];
      };
    };

  mods = {
    # The Palworld build of UE4SS (adds MemberVariableLayout.ini); predates v1.1, unconfirmed on it.
    ue4ss = {
      name = "UE4SS-Palworld.zip";
      hash = "sha256-RCskxpZBOkMJyKszIPPkt4MUSrMm4kHgIceQuU1M5T0=";
      url = "https://github.com/Okaetsu/RE-UE4SS/releases/download/palworld-4.0.0/UE4SS-Palworld.zip";
      page = "https://github.com/Okaetsu/RE-UE4SS/releases/tag/palworld-4.0.0";
      side = "client";
      type = "library";
      to = "Pal/Binaries/Win64";
    };
    # Keeps a started manual work or build interaction going across Alt+Tab and chat; ships enabled.txt.
    alt-tab-work-continuation = {
      name = "Keep-Working-While-Alt-Tabbed-0.1.3-client.4.zip";
      hash = "sha256-mTvl2gaNx/q5TOmffFWjaQymD//DBOIVjGFyPvShaRI=";
      url = "https://github.com/Darreans/Palworld-Background-Work/releases/download/v0.1.3-client.4/Keep-Working-While-Alt-Tabbed-0.1.3-client.4.zip";
      page = "https://github.com/Darreans/Palworld-Background-Work/releases/tag/v0.1.3-client.4";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/AltTabWorkContinuation";
    };
  };
}
