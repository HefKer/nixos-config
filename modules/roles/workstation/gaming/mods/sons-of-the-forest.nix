# Mod list for Sons of the Forest (ADR 0016); entries are what `mod fetch` prints, plus side, type, requires and where they land.
{
  appId = "1326470";
  title = "Sons of the Forest";
  install = "Sons Of The Forest";
  # The 2025-10-03 "Unity security update"; another installed buildid launches vanilla.
  build = "20228174";
  # RedLoader starts as a proxy version.dll, which Wine would take from its builtins.
  app.dllOverrides.version = "n,b";
  roots = [
    "version.dll"
    "doorstop_config.ini"
    "_Redloader"
    "Mods"
    "UserData"
  ];

  # Mod settings, kept when a stale writable dir is cleared and backed up.
  settings = [ "UserData/*.cfg" ];
  # Saves are shared, not owned: a guest's character lives here, and no mod adds anything to it, so every selection and vanilla play the same one.
  config = [
    "drive_c/users/steamuser/AppData/LocalLow/Endnight/SonsOfTheForest/SonsGameSettings.cfg"
    "drive_c/users/steamuser/AppData/LocalLow/Endnight/SonsOfTheForest/Saves/**"
  ];

  default = "starter";
  # Joining a friend's unmodded world, so client mods only.
  selections =
    let
      sides = [ "client" ];
      types = [
        "visual"
        "performance"
        "qol"
        "fix"
      ];
    in
    {
      starter = { inherit sides types; };
      # The starter set plus the mods whose multiplayer behaviour is unconfirmed.
      extras = {
        inherit sides types;
        playthrough = "extras";
      };
      # RedLoader with one small mod, to tell a loader problem from a mod's.
      loader-test = {
        inherit sides;
        types = [ "visual" ];
      };
    };

  mods = {
    redloader = {
      name = "Redloader.zip";
      hash = "sha256-FCm+4v5qWxuCuwakR3YrCen68HcTiWb7/mXGhxI/1Os=";
      url = "https://github.com/ToniMacaroni/RedLoader/releases/download/0.8.6/Redloader.zip";
      page = "https://github.com/ToniMacaroni/RedLoader/releases/tag/0.8.6";
      side = "client";
      type = "library";
      test = {
        hash = "sha256-FCm+4v5qWxuCuwakR3YrCen68HcTiWb7/mXGhxI/1Os=";
        build = "20228174";
        played = true;
      };
    };
    # 2D bag with search and crafting on the inventory key; client-only per its author.
    quick-inventory = {
      name = "quick-inventory-1.0.8.zip";
      hash = "sha256-15bIuROPZqQEPvRDPtPT54+g4p14xbVGd3ovhJcliYE=";
      url = "https://sotf-mods.com/mods/shokocc/quick-inventory/download/1.0.8";
      page = "https://sotf-mods.com/mods/shokocc/quick-inventory";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-15bIuROPZqQEPvRDPtPT54+g4p14xbVGd3ovhJcliYE=";
        build = "20228174";
        played = false;
      };
    };
    # Mouse wheel switches number-key items; client-only per its author.
    dynamic-hotbar = {
      name = "dynamic-hotbar-1.1.0.zip";
      hash = "sha256-h5FWUSrr3+wEMzdy5l2+YM5ApUZOsPSx91MqtRduUUE=";
      url = "https://sotf-mods.com/mods/shokocc/dynamic-hotbar/download/1.1.0";
      page = "https://sotf-mods.com/mods/shokocc/dynamic-hotbar";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-h5FWUSrr3+wEMzdy5l2+YM5ApUZOsPSx91MqtRduUUE=";
        build = "20228174";
        played = false;
      };
    };
    # Skips the player's own eating, bag, crafting and first-pickup animations.
    anim-and-cutscene-control = {
      name = "anim-and-cutscene-control-1.0.0.zip";
      hash = "sha256-lum4eRfbtmgKFfucK/6rtr57DTYh+PXCaf05O87YrOI=";
      url = "https://sotf-mods.com/mods/tonimacaroni/animandcutscenecontrol/download/1.0.0";
      page = "https://sotf-mods.com/mods/tonimacaroni/animandcutscenecontrol";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-lum4eRfbtmgKFfucK/6rtr57DTYh+PXCaf05O87YrOI=";
        build = "20228174";
        played = false;
      };
    };
    # Its switches are all off by default; this turns on every one but building.
    anim-and-cutscene-control-settings = {
      name = "AnimAndCutsceneControl.cfg";
      hash = "sha256-bA7Gp/pzAzcY9RIv8+M0fmDwPjzGGT1LDn5tQOIAJAs=";
      side = "client";
      type = "qol";
      requires = [ "anim-and-cutscene-control" ];
      to = "UserData";
      test = {
        hash = "sha256-bA7Gp/pzAzcY9RIv8+M0fmDwPjzGGT1LDn5tQOIAJAs=";
        build = "20228174";
        played = false;
      };
    };
    # A pushed log sled loads the logs or stones it touches; asks the host to remove each one.
    log-sled-auto-pickup = {
      name = "log-sled-auto-pickup-1.0.0.zip";
      hash = "sha256-ASSdHaX4lqeMDArsKHfd1arqna+Hy1JEEEsIe9lafPk=";
      url = "https://sotf-mods.com/mods/smokyace/logsledautopickup/download/1.0.0";
      page = "https://sotf-mods.com/mods/smokyace/logsledautopickup";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-ASSdHaX4lqeMDArsKHfd1arqna+Hy1JEEEsIe9lafPk=";
        build = "20228174";
        played = false;
      };
    };
    # Left Alt + wheel picks the snap point of a held log, stick or rock.
    snap-point-selector = {
      name = "snap-point-selector-1.0.0.zip";
      hash = "sha256-Tl9ETG7W6G4TpUaabACSmJsvAM0EIpYxAwxM3YIsTPE=";
      url = "https://sotf-mods.com/mods/bonne/snappointselectormod/download/1.0.0";
      page = "https://sotf-mods.com/mods/bonne/snappointselectormod";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-Tl9ETG7W6G4TpUaabACSmJsvAM0EIpYxAwxM3YIsTPE=";
        build = "20228174";
        played = false;
      };
    };
    # Loaded and total ammo of the held weapon.
    ammo-ui = {
      name = "ammo-ui-1.1.2.zip";
      hash = "sha256-msfwtBf7txdoDzzpaJbG5rkXhNorhvONZ+oNlxQBkq8=";
      url = "https://sotf-mods.com/mods/imaxel/ammoui/download/1.1.2";
      page = "https://sotf-mods.com/mods/imaxel/ammoui";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-msfwtBf7txdoDzzpaJbG5rkXhNorhvONZ+oNlxQBkq8=";
        build = "20228174";
        played = false;
      };
    };
    # Lifts the frame cap and idle waits of the loading screen only.
    optifine = {
      name = "optifine-1.1.0.zip";
      hash = "sha256-oy9rj300rz+ZGr8S7LmpaGaVwoofSNqarRwypTHtKsc=";
      url = "https://sotf-mods.com/mods/shokocc/optifine/download/1.1.0";
      page = "https://sotf-mods.com/mods/shokocc/optifine";
      side = "client";
      type = "performance";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-oy9rj300rz+ZGr8S7LmpaGaVwoofSNqarRwypTHtKsc=";
        build = "20228174";
        played = false;
      };
    };
    # Keeps one player appearance across joins, F9 to change; the loader-test selection's one mod.
    character-select = {
      name = "character-select-1.1.1.zip";
      hash = "sha256-tvR85e1FDFmRagREwj8l3sZT0L4ZM9IK1zPvMLhogt0=";
      url = "https://sotf-mods.com/mods/justinoros/character-select/download/1.1.1";
      page = "https://sotf-mods.com/mods/justinoros/character-select";
      side = "client";
      type = "visual";
      requires = [ "redloader" ];
      test = {
        hash = "sha256-tvR85e1FDFmRagREwj8l3sZT0L4ZM9IK1zPvMLhogt0=";
        build = "20228174";
        played = false;
      };
    };
    # Leaves an item in the world when the bag is full of it; multiplayer unverified by its author.
    no-full-pickup = {
      name = "no-full-pickup-0.1.3.zip";
      hash = "sha256-6WW9ZZRZhyFe2VDscjaAimG+VnuaUXxCh+1BJB1MRLc=";
      url = "https://sotf-mods.com/mods/ibrahimmods/no-full-pickup/download/0.1.3";
      page = "https://sotf-mods.com/mods/ibrahimmods/no-full-pickup";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      playthrough = [ "extras" ];
    };
    # Nearby items of the kinds switched on (sticks by default) go into the bag through the game's own pickup; guest use unstated by its author.
    auto-pickup = {
      name = "Auto_Pickup-122-1-7-4-1756575733.zip";
      hash = "sha256-knbRI2b52j99Z30ZswumXQ2xMLYEqH5tcSiPPUQyN/4=";
      page = "https://www.nexusmods.com/sonsoftheforest/mods/122?tab=files&file_id=627";
      side = "client";
      type = "qol";
      requires = [ "redloader" ];
      playthrough = [ "extras" ];
    };
  };
}
