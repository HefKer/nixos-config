# Mod list for Cyberpunk 2077 (ADR 0016); entries are what `mod fetch` prints, plus side, type and requires.
{
  appId = "1091500";
  title = "Cyberpunk 2077";
  install = "Cyberpunk 2077";
  # The verified build (update guard): another installed buildid launches vanilla.
  build = "27201887";
  # Wine prefers its builtin winmm/version.dll; RED4ext and Cyber Engine Tweaks ship their loaders as those DLLs.
  app.dllOverrides = {
    winmm = "n,b";
    version = "n,b";
  };
  # Every mod unpacks over the install dir; a file outside these fails the build.
  roots = [
    "archive"
    "bin"
    "engine"
    "mods"
    "r6"
    "red4ext"
  ];

  # Mod settings, kept when a stale writable dir is cleared and backed up.
  settings = [
    "red4ext/config.ini"
    "red4ext/plugins/mod_settings/user.ini"
    "bin/x64/plugins/cyber_engine_tweaks/*.json"
    "bin/x64/plugins/cyber_engine_tweaks/mods/*.json"
  ];
  # The game's own settings, shared by every selection: backed up, since an uninstall deletes the prefix.
  config = [
    "drive_c/users/steamuser/AppData/Local/CD Projekt Red/Cyberpunk 2077/UserSettings.json"
  ];
  # Each selection keeps its own saves.
  owned = [
    {
      "in" = "prefix";
      path = "drive_c/users/steamuser/Saved Games/CD Projekt Red/Cyberpunk 2077";
      save = true;
    }
  ];

  default = "default";
  selections.default = {
    sides = [
      "client"
      "shared"
      "server"
    ];
    types = [
      "visual"
      "performance"
      "qol"
      "fix"
      "content"
    ];
  };

  mods = {
    red4ext = {
      name = "red4ext-1.32.1.zip";
      hash = "sha256-iZ4we6d1z9SktY5g0YcVnsMGCnN1OHsHysqN7ejGIsE=";
      url = "https://github.com/wopss/RED4ext/releases/download/v1.32.1/red4ext-1.32.1.zip";
      page = "https://github.com/wopss/RED4ext/releases/tag/v1.32.1";
      side = "client";
      type = "library";
    };
    cet = {
      name = "cet_1_39_2.zip";
      hash = "sha256-DC3kOgIiHnfFuoCwfNAW7ELZxZ9eT9shs5GwOnd/tHE=";
      url = "https://github.com/maximegmd/CyberEngineTweaks/releases/download/v1.39.2/cet_1_39_2.zip";
      page = "https://github.com/maximegmd/CyberEngineTweaks/releases/tag/v1.39.2";
      side = "client";
      type = "library";
    };
    redscript = {
      name = "redscript-v1.0.5-windows.zip";
      hash = "sha256-Q5LAADLnrSg9dIPlKnGrMnn8+jp8V/RV93Bhb6g7KWc=";
      url = "https://github.com/jac3km4/redscript/releases/download/v1.0.5/redscript-v1.0.5-windows.zip";
      page = "https://github.com/jac3km4/redscript/releases/tag/v1.0.5";
      side = "client";
      type = "library";
    };
    archivexl = {
      name = "ArchiveXL-1.29.1.zip";
      hash = "sha256-Pu3vC/B9JWY7NU4ZlSDyPB8Ih1Nu5t85DnyxEaZGCoY=";
      url = "https://github.com/psiberx/cp2077-archive-xl/releases/download/v1.29.1/ArchiveXL-1.29.1.zip";
      page = "https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.29.1";
      side = "client";
      type = "library";
      requires = [ "red4ext" ];
    };
    tweakxl = {
      name = "TweakXL-1.13.1.zip";
      hash = "sha256-bMUTiW1FD4KBoY8gyhITncdoAICLzZgBRtL6wtQyoc0=";
      url = "https://github.com/psiberx/cp2077-tweak-xl/releases/download/v1.13.1/TweakXL-1.13.1.zip";
      page = "https://github.com/psiberx/cp2077-tweak-xl/releases/tag/v1.13.1";
      side = "client";
      type = "library";
      requires = [ "red4ext" ];
    };
    codeware = {
      name = "Codeware-1.22.2.zip";
      hash = "sha256-yJ2lfhG0Nu+uWEPg9RA01oOOTDlfDbrqLFlRkpMRNEo=";
      url = "https://github.com/psiberx/cp2077-codeware/releases/download/v1.22.2/Codeware-1.22.2.zip";
      page = "https://github.com/psiberx/cp2077-codeware/releases/tag/v1.22.2";
      side = "client";
      type = "library";
      requires = [
        "red4ext"
        "redscript"
      ];
    };
    mod-settings = {
      name = "mod_settings_v0.2.39.zip";
      hash = "sha256-j+h7UloJl2ItYWi4NwMee0jhgdJ+p/lsmLgwdUxBZ80=";
      url = "https://github.com/jackhumbert/mod_settings/releases/download/v0.2.39/mod_settings_v0.2.39.zip";
      page = "https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.39";
      side = "client";
      type = "library";
      requires = [
        "red4ext"
        "redscript"
        "archivexl"
      ];
    };
    input-loader = {
      name = "input_loader_v0.2.7.zip";
      hash = "sha256-egsaYojBnM0B1r98tcOSiWT3DpvE6uW5eMcAEfVJ/2M=";
      url = "https://github.com/jackhumbert/cyberpunk2077-input-loader/releases/download/v0.2.7/input_loader_v0.2.7.zip";
      page = "https://github.com/jackhumbert/cyberpunk2077-input-loader/releases/tag/v0.2.7";
      side = "client";
      type = "library";
      requires = [ "red4ext" ];
    };
    native-settings = {
      name = "Native_Settings_UI_1.97-167644.zip";
      hash = "sha256-j5xvWw7xk/CIN25zhjREkXm58zPCZhD7vNCxehTb+5A=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/3518?tab=files&file_id=167644";
      side = "client";
      type = "library";
      requires = [ "cet" ];
    };
    limited-hud = {
      name = "Limited_HUD-177960.zip";
      hash = "sha256-SpNbcX5ymlzXU199CZxO8+22jwOA76pYDOkL26/yoKc=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/2592?tab=files&file_id=177960";
      side = "client";
      type = "qol";
      requires = [
        "archivexl"
        "codeware"
        "input-loader"
        "mod-settings"
        "red4ext"
        "redscript"
      ];
    };
    improved-minimap-zoom = {
      name = "Improved_Minimap_Zoom-2959-2-0-2-1754457542.zip";
      hash = "sha256-esRyyLeyuTg9nrOExXPgpVXq0Nmk1Q1P4kUXMGOu6sk=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/2959?tab=files&file_id=116503";
      side = "client";
      type = "qol";
      requires = [
        "mod-settings"
        "red4ext"
        "redscript"
      ];
    };
    immersive-timeskip = {
      name = "Immersive_Timeskip-168277.zip";
      hash = "sha256-lRe/FVEKv06GhVMhbY9Tr+3w+tUGFyYidUNCOYamY5Y=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/5115?tab=files&file_id=168277";
      side = "client";
      type = "qol";
      requires = [
        "codeware"
        "input-loader"
        "mod-settings"
        "red4ext"
        "redscript"
      ];
    };
    stash-search = {
      name = "Stash_Search-14264-1-1-0-1715929772.zip";
      hash = "sha256-EzJT5Rgfl8ALZqGhpfjYX3n1I+rNv8EIW3RfoP7orak=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/14264?tab=files&file_id=77762";
      side = "client";
      type = "qol";
      requires = [
        "codeware"
        "red4ext"
        "redscript"
      ];
    };
    backpack-search = {
      name = "Backpack_Search-14264-1-2-1-1752387587.zip";
      hash = "sha256-EELqrr3HsdARRIEVPwYsayFpJz2PseYcx/tPyuUbhj0=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/14264?tab=files&file_id=113478";
      side = "client";
      type = "qol";
      requires = [
        "codeware"
        "red4ext"
        "redscript"
      ];
    };
    smarter-scrapper = {
      name = "Smarter_Scrapper-2687-2-3-6-1774445898.zip";
      hash = "sha256-fNhPHunUKLl0dGRcQeBZE6oQN0IQSG3fgYXdUxzSlSo=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/2687?tab=files&file_id=140448";
      side = "client";
      type = "qol";
      requires = [
        "mod-settings"
        "red4ext"
        "redscript"
      ];
    };
    named-saves = {
      name = "Named_Saves-191361.zip";
      hash = "sha256-lXS0yt4p9iHvmVLrPBqQMnNmWhPb2vi6dfPEcfey9q4=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/4521?tab=files&file_id=191361";
      side = "client";
      type = "qol";
      requires = [
        "codeware"
        "red4ext"
        "redscript"
      ];
    };
    wheelman = {
      name = "Wheelman_1.0-168882.zip";
      hash = "sha256-sSAZTERAYvXJ4+PziZHnNECsFu7eVym8W2vG16faQTI=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/36098?tab=files&file_id=168882";
      side = "client";
      type = "qol";
      requires = [ "cet" ];
    };
    hud-fixes = {
      name = "HUD_Fixes-174933.zip";
      hash = "sha256-+H1n/RQevRuBjLN6fCCcU2vJ6NCIgo8yvrXY9rqB4j4=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/4011?tab=files&file_id=174933";
      side = "client";
      type = "fix";
      requires = [ "cet" ];
    };
    quest-trigger-fixes = {
      name = "QuestTriggerFixes_1.3_Compatibility-169680.zip";
      hash = "sha256-u+Y2DMOIwlcBrYE13/+mkhFbElCbZcTLu4J/jurMB2E=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/17980?tab=files&file_id=169680";
      side = "client";
      type = "fix";
      requires = [
        "archivexl"
        "cet"
        "red4ext"
      ];
    };
    map-waypoint-bug-fixes = {
      name = "MapWaypointBugFixes-192582.zip";
      hash = "sha256-xUK9UxTGBLH/fxK+7hlJ88Q9utDavJT6SPC5x9UNc6Y=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/32175?tab=files&file_id=192582";
      side = "client";
      type = "fix";
      requires = [
        "red4ext"
        "redscript"
      ];
    };
    nova-lut = {
      name = "Nova_LUT_4-11622-4-0-0-1778395014.zip";
      hash = "sha256-rFRe9CWSVKffy/OUi1sCqrFqFMJvVWt6BDpLN92XiRE=";
      page = "https://www.nexusmods.com/cyberpunk2077/mods/11622?tab=files&file_id=144813";
      side = "client";
      type = "visual";
    };
  };
}
