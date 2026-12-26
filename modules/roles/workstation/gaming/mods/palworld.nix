# Mod list for Palworld (ADR 0016); entries are what `mod fetch` prints, plus side, type, requires and where they land.
{
  appId = "1623730";
  title = "Palworld";
  install = "Palworld";
  # v1.1.1 "Bug fixes"; another installed buildid launches vanilla.
  build = "27405241";
  # UE4SS (dwmapi.dll) and Pal Toolkit (winmm.dll) load as proxy DLLs, which Wine would take from its builtins.
  app.dllOverrides = {
    dwmapi = "n,b";
    winmm = "n,b";
  };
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
  config = [
    "drive_c/users/steamuser/AppData/Local/Pal/Saved/Config/**"
    # Where mods such as HUD Locator keep their options.
    "drive_c/users/steamuser/AppData/Local/Pal/Saved/Mods/**"
    # Pal Insight's and its Quick Stack's live settings; shared, since Pal Insight saves by renaming its file, which a per-selection bind mount refuses.
    "drive_c/users/steamuser/AppData/Local/Pal/Saved/PalInsight*Settings.lua"
    # SmartCraft's standing orders, one pair per world.
    "drive_c/users/steamuser/AppData/Local/Pal/Saved/PalCraftingBills-*"
    # What our own mods (pkgs/pal-mods) remember, one file per mod and world.
    "drive_c/users/steamuser/AppData/Local/Pal/Saved/OwnMod-*"
  ];
  # BPModLoaderMod, which UE4SS ships, logs an actor in each map it enters; PL_Title is the main menu's.
  loadTest = {
    log = "Pal/Binaries/Win64/ue4ss/UE4SS.log";
    ready = "BPModLoaderMod.*/PL_Title\\.PL_Title";
    crashes = "drive_c/users/steamuser/AppData/Local/Pal/Saved/Crashes";
  };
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
    # The Palworld build of UE4SS (adds MemberVariableLayout.ini).
    ue4ss = {
      name = "UE4SS-Palworld.zip";
      hash = "sha256-RCskxpZBOkMJyKszIPPkt4MUSrMm4kHgIceQuU1M5T0=";
      url = "https://github.com/Okaetsu/RE-UE4SS/releases/download/palworld-4.0.0/UE4SS-Palworld.zip";
      page = "https://github.com/Okaetsu/RE-UE4SS/releases/tag/palworld-4.0.0";
      side = "client";
      type = "library";
      to = "Pal/Binaries/Win64";
      test = {
        hash = "sha256-RCskxpZBOkMJyKszIPPkt4MUSrMm4kHgIceQuU1M5T0=";
        build = "27405241";
        played = true;
      };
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
      test = {
        hash = "sha256-mTvl2gaNx/q5TOmffFWjaQymD//DBOIVjGFyPvShaRI=";
        build = "27405241";
        played = false;
      };
    };
    # Pal stats, IVs, passives and drops on inspect, Potential on health bars, Palbox search; client-only per its author.
    pal-insight = {
      name = "Pal_Insight-26950.zip";
      hash = "sha256-Pf75yATcPDz+zgE4aWIUbNUTrMpjYoILhJrOtBNWAlk=";
      page = "https://www.nexusmods.com/palworld/mods/4638?tab=files&file_id=26950";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      # Its README and changelog sit beside Pal/.
      root = "Pal";
      to = "Pal";
      test = {
        hash = "sha256-Pf75yATcPDz+zgE4aWIUbNUTrMpjYoILhJrOtBNWAlk=";
        build = "27405241";
        played = false;
      };
    };
    pal-mini-map = {
      name = "PalMiniMap.zip";
      hash = "sha256-mL/k0qH58dqUA/WQbZKicdwRQxkutLIIjj0w0tIeec0=";
      url = "https://github.com/jeankassio/PalMiniMap/releases/download/2.3.8/PalMiniMap.zip";
      page = "https://github.com/jeankassio/PalMiniMap/releases/tag/2.3.8";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      # Its keys go in config.ini, which the list's config* glob keeps.
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/PalMiniMap/minimap_settings.json" ];
      test = {
        hash = "sha256-mL/k0qH58dqUA/WQbZKicdwRQxkutLIIjj0w0tIeec0=";
        build = "27405241";
        played = false;
      };
    };
    # In-world markers for chosen Pal species, effigies, journals, chests and eggs; menu on Alt+F6; client-only per its author.
    hud-locator = {
      name = "HUDLocator_v2.14.1-24652.zip";
      hash = "sha256-/KJ1wSugQu6y3T87xUX57ba1z59PD4Vw9vrHjiccldo=";
      page = "https://www.nexusmods.com/palworld/mods/3932?tab=files&file_id=24652";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/HUDLocator";
      test = {
        hash = "sha256-/KJ1wSugQu6y3T87xUX57ba1z59PD4Vw9vrHjiccldo=";
        build = "27405241";
        played = false;
      };
    };
    # Collectibles on the map and compass; a native DLL on the map widget.
    map-collectables-overhauled = {
      name = "MapCollectablesOverhauled-2.1.3-23722.zip";
      hash = "sha256-HLEONdqku/HS8HxWA0AgJYDNMbM7atp+b5wX7W5vXEU=";
      page = "https://www.nexusmods.com/palworld/mods/3724?tab=files&file_id=23722";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      settings = [
        "Pal/Binaries/Win64/ue4ss/Mods/MapCollectablesNative/Settings.ini"
        "Pal/Binaries/Win64/ue4ss/Mods/MapCollectablesNative/Presets.ini"
      ];
      test = {
        hash = "sha256-HLEONdqku/HS8HxWA0AgJYDNMbM7atp+b5wX7W5vXEU=";
        build = "27405241";
        played = false;
      };
    };
    # Fast travel from the world map anywhere, to points already unlocked; the game does the teleport; client-only per its author.
    remote-fast-travel = {
      name = "workshop-1623730-3762839811-1797921215.tar";
      hash = "sha256-qTKO5mL+qmOTReCK0U4bCSNvEizdvi06Pck2D5E+yac=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3762839811";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Scripts";
      to = "Pal/Binaries/Win64/ue4ss/Mods/RemoteFastTravel/Scripts";
      test = {
        hash = "sha256-qTKO5mL+qmOTReCK0U4bCSNvEizdvi06Pck2D5E+yac=";
        build = "27405241";
        played = false;
      };
    };
    # The Workshop package leaves enabling to the game's loader, so UE4SS needs this marker to load it.
    remote-fast-travel-enabled = {
      name = "enabled.txt";
      hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
      side = "client";
      type = "qol";
      requires = [ "remote-fast-travel" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/RemoteFastTravel";
      test = {
        hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
        build = "27405241";
        played = false;
      };
    };
    # Circles on the map where Pals caught fewer than N times live (N set in its panel).
    pal-spawn-finder = {
      name = "PalSpawnFinder-1.3.0.tar";
      hash = "sha256-z9DvwVKAf8cCUpSxOKlC1QYIz4Wbg2N26gQVlJIXuUU=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3812669200";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "UE4SS/Mods";
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/PalSpawnFinder/settings.ini" ];
      test = {
        hash = "sha256-z9DvwVKAf8cCUpSxOKlC1QYIz4Wbg2N26gQVlJIXuUU=";
        build = "27405241";
        played = false;
      };
    };
    pal-spawn-finder-logic = {
      name = "PalSpawnFinder-1.3.0.tar";
      hash = "sha256-z9DvwVKAf8cCUpSxOKlC1QYIz4Wbg2N26gQVlJIXuUU=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3812669200";
      side = "client";
      type = "qol";
      requires = [ "pal-spawn-finder" ];
      root = "LogicMods";
      to = "Pal/Content/Paks/LogicMods";
      test = {
        hash = "sha256-z9DvwVKAf8cCUpSxOKlC1QYIz4Wbg2N26gQVlJIXuUU=";
        build = "27405241";
        played = false;
      };
    };
    # IVs and gender for each Pal on the incubator results screen; side unstated, UI only.
    incubator-ivs = {
      name = "Incubator_IVs_-_Steam-26685.zip";
      hash = "sha256-nyqwabdXOlEFyFZtd1bUEZPc4pwdvB+TXlOG8HFn1iI=";
      page = "https://www.nexusmods.com/palworld/mods/5175?tab=files&file_id=26685";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Pal";
      to = "Pal";
      test = {
        hash = "sha256-nyqwabdXOlEFyFZtd1bUEZPc4pwdvB+TXlOG8HFn1iI=";
        build = "27405241";
        played = false;
      };
    };
    # Freezes the build preview to nudge position and rotation; the host still validates placement.
    perfect-placement = {
      name = "PerfectPlacement-26699.zip";
      hash = "sha256-mH3aTEcvRfTP7ajDF19sbIhb+iSyMFhSTXs6C/lwQwk=";
      page = "https://www.nexusmods.com/palworld/mods/3884?tab=files&file_id=26699";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Pal";
      to = "Pal";
      # Its keys, moved off the numpad.
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/shared/PerfectPlacement_user.lua" ];
      test = {
        hash = "sha256-mH3aTEcvRfTP7ajDF19sbIhb+iSyMFhSTXs6C/lwQwk=";
        build = "27405241";
        played = false;
      };
    };
    # Base Doctor: why each worker idles or sticks, unstick and job pinning (host only); a native DLL without UE4SS.
    pal-toolkit = {
      name = "PalToolkit_1.3.0-26952.zip";
      hash = "sha256-ftzKR6nrzWaIu64nTa6qjfburrGEYehwKW3jlV7vb/Y=";
      page = "https://www.nexusmods.com/palworld/mods/6217?tab=files&file_id=26952";
      side = "server";
      type = "qol";
      # Beside Pal/ sit a Windows setup program and a README.
      root = "Pal";
      to = "Pal";
      settings = [ "Pal/Binaries/Win64/PalToolkit/PalToolkit.ini" ];
      test = {
        hash = "sha256-ftzKR6nrzWaIu64nTa6qjfburrGEYehwKW3jlV7vb/Y=";
        build = "27405241";
        played = false;
      };
    };
    # Shares food across the guild's feed boxes; host only.
    guild-feed-box-sync = {
      name = "GuildFeedBox-0.4.2-manual.zip";
      hash = "sha256-mseVZ9xdweDFrTUXCBlX7t8qHje+pTrNkD/hNYbp8mI=";
      url = "https://github.com/Stians92/palworld-guild-feed-box-sync/releases/download/v0.4.2/GuildFeedBox-0.4.2-manual.zip";
      page = "https://github.com/Stians92/palworld-guild-feed-box-sync/releases/tag/v0.4.2";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      test = {
        hash = "sha256-mseVZ9xdweDFrTUXCBlX7t8qHje+pTrNkD/hNYbp8mI=";
        build = "27405241";
        played = false;
      };
    };
    # Expedition crews earn XP; tuning goes in a config.lua made from its config.lua.example.
    expedition-xp = {
      name = "ExpeditionXP-1.6.4-23750.zip";
      hash = "sha256-LA9he5BVQVSSe5NzM1x6XeHDm0DzQThqzGBmM81CcRw=";
      page = "https://www.nexusmods.com/palworld/mods/4315?tab=files&file_id=23750";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "ExpeditionXP";
      to = "Pal/Binaries/Win64/ue4ss/Mods/ExpeditionXP";
      test = {
        hash = "sha256-LA9he5BVQVSSe5NzM1x6XeHDm0DzQThqzGBmM81CcRw=";
        build = "27405241";
        played = false;
      };
    };
    # Breeding routes from the Pals you own, with passives, genders and a tree; also sends parents to a farm.
    smart-breeding-planner = {
      name = "Smart_Breeding_Planner-27156.zip";
      hash = "sha256-HuVdUiu+o3iErV+t2a4ceAuCG8fIERScCx0FUYoOAMM=";
      page = "https://www.nexusmods.com/palworld/mods/4341?tab=files&file_id=27156";
      side = "client";
      type = "qol";
      requires = [
        "ue4ss"
        "smart-breeding-planner-ui"
        "smart-breeding-planner-settings"
      ];
      root = "BreedingHelper";
      to = "Pal/Binaries/Win64/ue4ss/Mods/BreedingHelper";
      # Its options, presets, saved plans, exclusions and teams, written beside the game's exe.
      settings = [ "Pal/Binaries/Win64/BreedingHelper_*.txt" ];
    };
    # Its panel, which has to match the scripts' version. The pak sits at the archive's top, so an unused copy of the scripts lands in ~mods too.
    smart-breeding-planner-ui = {
      name = "Smart_Breeding_Planner-27156.zip";
      hash = "sha256-HuVdUiu+o3iErV+t2a4ceAuCG8fIERScCx0FUYoOAMM=";
      page = "https://www.nexusmods.com/palworld/mods/4341?tab=files&file_id=27156";
      side = "client";
      type = "qol";
      to = "Pal/Content/Paks/~mods";
    };
    # On F12, since No Building Restrictions hardcodes its default F8; plans open as a tree.
    smart-breeding-planner-settings = {
      name = "BreedingHelper_config.txt";
      hash = "sha256-2VYGRM8hn8RVQe40owR2QBeNpR4u9Dhxsizvp4LpBhU=";
      side = "client";
      type = "qol";
      to = "Pal/Binaries/Win64";
    };
    # Stores the backpack across the base, empty fitting chests included, and routes food, eggs and medicine to stations; default key F5.
    pal-insight-quick-stack = {
      name = "Pal_Insight_Quick_Stack-26767.zip";
      hash = "sha256-xlroXakChYzMhVGfvZ4ohru+/Bh0WVCNvG7r9dKMgpA=";
      page = "https://www.nexusmods.com/palworld/mods/5474?tab=files&file_id=26767";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Pal";
      to = "Pal";
      test = {
        hash = "sha256-xlroXakChYzMhVGfvZ4ohru+/Bh0WVCNvG7r9dKMgpA=";
        build = "27405241";
        played = true;
      };
    };
    # Building and crafting draw on every base's chests; the host checks and consumes, so both ends need it.
    brick-shared-storage = {
      name = "workshop-1623730-3798143466-1798016360.tar";
      hash = "sha256-51FR7FUk3T5uvGXQOObwCvCqRAID8j9bUXEOAg4zfhQ=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3798143466";
      side = "shared";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Scripts";
      to = "Pal/Binaries/Win64/ue4ss/Mods/BrickSharedStorage/Scripts";
      test = {
        hash = "sha256-51FR7FUk3T5uvGXQOObwCvCqRAID8j9bUXEOAg4zfhQ=";
        build = "27405241";
        played = true;
      };
    };
    brick-shared-storage-enabled = {
      name = "enabled.txt";
      hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
      side = "shared";
      type = "qol";
      requires = [ "brick-shared-storage" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/BrickSharedStorage";
      test = {
        hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
        build = "27405241";
        played = true;
      };
    };
    # Returns stuck base workers on its own; Pal Toolkit's Base Doctor does the same by hand.
    base-worker-unstuck = {
      name = "Base_Worker_Unstuck-26270.zip";
      hash = "sha256-Ue6wesztyagMQJW2veZGZS6jr3v50za9IVVSXDppXuw=";
      page = "https://www.nexusmods.com/palworld/mods/6075?tab=files&file_id=26270";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      test = {
        hash = "sha256-Ue6wesztyagMQJW2veZGZS6jr3v50za9IVVSXDppXuw=";
        build = "27405241";
        played = false;
      };
    };
    # The Ring of Mercy spares a wild Pal until its species reaches the capture bonus cap, then lets the hit kill; it acts where damage is computed, so solo only. Ctrl+K menu, settings per world.
    smart-mercy = {
      name = "SmartMercy-1.1.7.tar";
      hash = "sha256-RocCmGiVBJrpF6Q33kE0sCh1tCeXA/n9BoOE35J4YqA=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3857285488";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Scripts";
      to = "Pal/Binaries/Win64/ue4ss/Mods/SmartMercy/Scripts";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/shared/SmartMercy*.ini" ];
      test = {
        hash = "sha256-RocCmGiVBJrpF6Q33kE0sCh1tCeXA/n9BoOE35J4YqA=";
        build = "27405241";
        played = false;
      };
    };
    smart-mercy-enabled = {
      name = "enabled.txt";
      hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
      side = "server";
      type = "qol";
      requires = [ "smart-mercy" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/SmartMercy";
      test = {
        hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
        build = "27405241";
        played = false;
      };
    };
    # Burn and poison can't take the last HP from a target last hit by a Mercy holder (you with the ring, a ridden Pal, a Pal with Mercy Hit); Smart Mercy's finishing blow is an Attack, so it still kills. Authority only.
    true-mercy = {
      name = "TrueMercy-1.2.1-311695b.tar.gz";
      hash = "sha256-5+Ud0lSvPhIhXa74CK975sJMaXl+ECXfXeaU0YrR6tk=";
      url = "https://github.com/SSyl/Palworld-TrueMercy/archive/311695bf32c9f2bb0037173ef0bd158b6d90526a.tar.gz";
      page = "https://github.com/SSyl/Palworld-TrueMercy";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Palworld-TrueMercy-311695bf32c9f2bb0037173ef0bd158b6d90526a";
      to = "Pal/Binaries/Win64/ue4ss/Mods/TrueMercy";
      test = {
        hash = "sha256-5+Ud0lSvPhIhXa74CK975sJMaXl+ECXfXeaU0YrR6tk=";
        build = "27405241";
        played = false;
      };
    };
    # A "Spare" slice on the Q partner wheel gives the partner Pal the game's NonKilling effect and keeps its burn and poison off the last HP; authority only.
    mercy-command = {
      name = "MercyCommand-1.4.3.tar";
      hash = "sha256-F+W8IKe5A0rzy4DQP/uY1dq8h3FaWP3rRvxwbFXgiWU=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3836349985";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Scripts";
      to = "Pal/Binaries/Win64/ue4ss/Mods/MercyCommand/Scripts";
      settings = [
        "Pal/Binaries/Win64/ue4ss/Mods/MercyCommand/user_config.lua"
        "Pal/Binaries/Win64/ue4ss/Mods/MercyCommand/state.txt"
      ];
      test = {
        hash = "sha256-F+W8IKe5A0rzy4DQP/uY1dq8h3FaWP3rRvxwbFXgiWU=";
        build = "27405241";
        played = false;
      };
    };
    mercy-command-enabled = {
      name = "enabled.txt";
      hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
      side = "server";
      type = "qol";
      requires = [ "mercy-command" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/MercyCommand";
      test = {
        hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
        build = "27405241";
        played = false;
      };
    };
    # Loads JSON mods from its mods folder, which each PalSchema mod below lands in. Only solo mods use it.
    palschema = {
      name = "PalSchema_0.6.73.zip";
      hash = "sha256-eCs//TbF1RQMHZFGCpiN8e7A8qGYShpdb5EnnMp/yiQ=";
      url = "https://github.com/Okaetsu/PalSchema/releases/download/0.6.73/PalSchema_0.6.73.zip";
      page = "https://github.com/Okaetsu/PalSchema/releases/tag/0.6.73";
      side = "shared";
      type = "library";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/PalSchema/config/config.json" ];
      permanent = "the content of every PalSchema mod in it, and possibly the save itself";
      test = {
        hash = "sha256-eCs//TbF1RQMHZFGCpiN8e7A8qGYShpdb5EnnMp/yiQ=";
        build = "27405241";
        played = false;
      };
    };
    # Grapple guns reach twice as far and pull faster, with no cooldown past Mk1; both ends need it.
    better-grapple = {
      name = "BetterGrapple-2x-1.0.0-26737.zip";
      hash = "sha256-yG+VcmdUwsqBZJSfRWneADvGq2coOLu2TbyWSyEm7GA=";
      page = "https://www.nexusmods.com/palworld/mods/6233?tab=files&file_id=26737";
      side = "shared";
      type = "qol";
      requires = [ "palschema" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/PalSchema/mods";
      test = {
        hash = "sha256-yG+VcmdUwsqBZJSfRWneADvGq2coOLu2TbyWSyEm7GA=";
        build = "27405241";
        played = false;
      };
    };
    # The aim reticle accepts targets out to the longer cable; ships enabled.txt.
    grapple-reticle-range = {
      name = "GrappleReticleRange-1.0.0-26740.zip";
      hash = "sha256-YWfAbZYYKpllXvpXFOKE8MJ6T1YAa+nTkaj6jEnHskM=";
      page = "https://www.nexusmods.com/palworld/mods/6233?tab=files&file_id=26740";
      side = "shared";
      type = "qol";
      requires = [ "better-grapple" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      test = {
        hash = "sha256-YWfAbZYYKpllXvpXFOKE8MJ6T1YAa+nTkaj6jEnHskM=";
        build = "27405241";
        played = false;
      };
    };
    # Fishing skips the reeling mini-game; replaces the fishing blueprint and widget; client-only per its author.
    auto-fishing = {
      name = "Auto_Fishing_Instant_Catch-1.0.0-26817.zip";
      hash = "sha256-aeeGcNZU8RyUANJ9JlZeXfr9WECAwz7F3pM8eSgtRII=";
      page = "https://www.nexusmods.com/palworld/mods/6244?tab=files&file_id=26817";
      side = "client";
      type = "qol";
      root = "AutoFishing";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-aeeGcNZU8RyUANJ9JlZeXfr9WECAwz7F3pM8eSgtRII=";
        build = "27405241";
        played = false;
      };
    };
    # A building that swaps two same-species Pals' passives for gold, sanity and a sickness.
    trait-transplantation = {
      name = "TraitTransplantation-1.3.0-26569.zip";
      hash = "sha256-R9iphmyZ+uuHfB6hvBas321Rv7g025VAWn9/kdrHz/E=";
      page = "https://www.nexusmods.com/palworld/mods/6170?tab=files&file_id=26569";
      side = "shared";
      type = "content";
      requires = [ "palschema" ];
      root = "Mods/NativeMods/UE4SS/Mods";
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/TraitTransplantation/Scripts/config.lua" ];
      permanent = "every standing table, and possibly the save itself, unless all are dismantled first";
      test = {
        hash = "sha256-R9iphmyZ+uuHfB6hvBas321Rv7g025VAWn9/kdrHz/E=";
        build = "27405241";
        played = false;
      };
    };
    # A pharmacy building whose 100 medicine slots every guild base shares; Alt+L near one sets its lantern.
    guild-pharmacy = {
      name = "Starkys_Lucky_Paw_Guild_Pharmacy-1-27129.zip";
      hash = "sha256-lSKFhoVZMfe1OYcHFKurEB3YZ0L2dVELV3qPFST3DpY=";
      page = "https://www.nexusmods.com/palworld/mods/6309?tab=files&file_id=27129";
      side = "shared";
      type = "content";
      requires = [ "palschema" ];
      root = "Pal";
      to = "Pal";
      permanent = "every pharmacy and the medicine in it";
      test = {
        hash = "sha256-lSKFhoVZMfe1OYcHFKurEB3YZ0L2dVELV3qPFST3DpY=";
        build = "27405241";
        played = false;
      };
    };
    # Standing craft orders ("bills") the base's workbenches fill on their own; K opens them. Checks IsStandalone, so solo only.
    smartcraft = {
      name = "SmartCraft-1.0.6-27126.zip";
      hash = "sha256-ufGnwiiPhm/ZD1MS9Sm8jnB7hoEH7mE03DiUeq4Sosg=";
      page = "https://www.nexusmods.com/palworld/mods/6293?tab=files&file_id=27126";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Pal";
      to = "Pal";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/SmartCraft/Scripts/smartcraft_settings.lua" ];
      test = {
        hash = "sha256-ufGnwiiPhm/ZD1MS9Sm8jnB7hoEH7mE03DiUeq4Sosg=";
        build = "27405241";
        played = true;
      };
    };
    # Every 2 s, items lying in a base go to its chests through the game's own move request; authority only.
    base-item-sweep = {
      name = "ValBaseItemSweep-1.0-26531.zip";
      hash = "sha256-qyoxc9+705WLzsWGTY3Nf2IBVUBieh4OjyJxSM2kGWI=";
      page = "https://www.nexusmods.com/palworld/mods/6197?tab=files&file_id=26531";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "ValBaseItemSweep";
      to = "Pal/Binaries/Win64/ue4ss/Mods/ValBaseItemSweep";
      test = {
        hash = "sha256-qyoxc9+705WLzsWGTY3Nf2IBVUBieh4OjyJxSM2kGWI=";
        build = "27405241";
        played = false;
      };
    };
    # Drops get picked up on their own; replaces the whole drop-item blueprint, a re-upload of ModsByTat's Auto Looter, which it doesn't need.
    auto-looter = {
      name = "AutoLooter-Hotfix-1-26650.7z";
      hash = "sha256-wGo8KQ2jTy5bgeeL9Y9+ggT30N+GG9faHl+r28Mdlwk=";
      page = "https://www.nexusmods.com/palworld/mods/6224?tab=files&file_id=26650";
      side = "server";
      type = "qol";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-wGo8KQ2jTy5bgeeL9Y9+ggT30N+GG9faHl+r28Mdlwk=";
        build = "27405241";
        played = false;
      };
    };
    # Picks up loose stone and Nightstar Sand around you while switched on (Shift+F8, off at every world load), and dropped loot with it; asks the host for each item, so it needs nothing on the server.
    pal-autoloot = {
      name = "PalAutoloot-2.6-23544.rar";
      hash = "sha256-ZDMyGm2X2+W/Q/lDy3Anc2eikC5RxoAqoI4vgwk216k=";
      page = "https://www.nexusmods.com/palworld/mods/4724?tab=files&file_id=23544";
      side = "client";
      type = "qol";
      requires = [
        "pal-autoloot-settings"
        "ue4ss"
      ];
      root = "PalAutoloot";
      to = "Pal/Binaries/Win64/ue4ss/Mods/PalAutoloot";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/PalAutoloot/Scripts/PalAutoloot.ini" ];
    };
    # Stone only within 15 m, never in a base; its menu moves to Shift+F11, and the chest burst and debug scan to F24 and F23, since it can't unbind a key.
    pal-autoloot-settings = {
      name = "PalAutoloot.ini";
      hash = "sha256-YnjSSzEQZAfyIAQPBz4QC9ibJKdTCtn6eIUS7XgjnR4=";
      side = "client";
      type = "qol";
      to = "Pal/Binaries/Win64/ue4ss/Mods/PalAutoloot/Scripts";
      overrides = [ "pal-autoloot" ];
    };
    # Our own: crafting benches drop recipes for bags, Pal gear and other keep-forever items once crafted, lower rarities and outgrown tools, plus any hidden by hand (Shift+click; Shift+F10 shows them).
    recipe-hider = {
      own = "RecipeHider";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/RecipeHider";
    };
    # A Mod Configs page in the game's options that edits each mod's own settings file, and writes the values set there back at every launch (values.tsv), over any edit made outside it. Its presets and Restore to Default also rewrite the files Smart Utilities tracks its slots in.
    universal-config-manager = {
      name = "Universal_Config_Manager-1.5.0-26572.zip";
      hash = "sha256-vfa8s+T+c+aF6mvsOf/nQJrkhq5XoHdYxzRDGI7R/Bo=";
      page = "https://www.nexusmods.com/palworld/mods/5545?tab=files&file_id=26572";
      side = "client";
      type = "qol";
      requires = [
        "ue4ss"
        "universal-config-manager-offline"
      ];
      root = "Pal";
      to = "Pal";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/UniversalConfigManager/*.tsv" ];
      test = {
        hash = "sha256-vfa8s+T+c+aF6mvsOf/nQJrkhq5XoHdYxzRDGI7R/Bo=";
        build = "27405241";
        played = true;
      };
    };
    # checkForUpdates = false in a file of ours: its DLL reads that name in any .lua in Scripts, and its license bars changing its own config.lua.
    universal-config-manager-offline = {
      name = "update-check-off.lua";
      hash = "sha256-ka8uKpJm69H6Qt2yEOMe9rdeoQ7qCKJ+rAguKTUOBYA=";
      side = "client";
      type = "qol";
      to = "Pal/Binaries/Win64/ue4ss/Mods/UniversalConfigManager/Scripts";
      test = {
        hash = "sha256-ka8uKpJm69H6Qt2yEOMe9rdeoQ7qCKJ+rAguKTUOBYA=";
        build = "27405241";
        played = false;
      };
    };
    # Our own: the player walks through viewing cage walls to trade with captured merchants; Pals stay in. Solo, since servers can't build cages.
    cage-walk-in = {
      own = "CageWalkIn";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/CageWalkIn";
    };
    # Base Pals show at half size, the model only (collision unchanged); client-only, tested by its author on a dedicated server. Scale and mode in its config.lua.
    small-base-pals = {
      name = "SmallBasePals-50-1.0.1-26271.zip";
      hash = "sha256-zrMdamzPC4CBuVnGQb4BT3G2kIDyHXpl2YO984QXlQE=";
      page = "https://www.nexusmods.com/palworld/mods/6113?tab=files&file_id=26271";
      side = "client";
      type = "visual";
      requires = [ "ue4ss" ];
      root = "Pal";
      to = "Pal";
      settings = [ "Pal/Binaries/Win64/ue4ss/Mods/SmallBasePals/Scripts/config.lua" ];
      test = {
        hash = "sha256-zrMdamzPC4CBuVnGQb4BT3G2kIDyHXpl2YO984QXlQE=";
        build = "27405241";
        played = false;
      };
    };
    # Shared Lua library Smart Utilities loads from its folder.
    slib = {
      name = "SLib-1.12-27027.zip";
      hash = "sha256-PsvG67Igfzg/3pdnW1u6KPc0EIty/hMLF+THOoTlE/I=";
      page = "https://www.nexusmods.com/palworld/mods/6281?tab=files&file_id=27027";
      side = "server";
      type = "library";
      requires = [ "ue4ss" ];
      root = "Mods";
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      permanent = "what Smart Utilities holds, which needs it";
      test = {
        hash = "sha256-PsvG67Igfzg/3pdnW1u6KPc0EIty/hMLF+THOoTlE/I=";
        build = "27405241";
        played = true;
      };
    };
    # Dedicated mount and tool slots behind Left Alt, plus a sphere suggestion on aimed Pals; Combat.dll (MinHook) matches its GitHub source tree. It adds slots to saved containers.
    smart-utilities = {
      name = "Smart_Utilities-2.1.0-27096.zip";
      hash = "sha256-/JG/uQSnzJ6CfK5WqTgmWxQSgLjaGdmpDVNieoRctVw=";
      page = "https://www.nexusmods.com/palworld/mods/6209?tab=files&file_id=27096";
      side = "server";
      type = "qol";
      requires = [ "slib" ];
      root = "Mods";
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      settings = [
        "Pal/Binaries/Win64/ue4ss/Mods/SmartUtilities/Scripts/config.lua"
        "Pal/Binaries/Win64/ue4ss/Mods/SmartUtilities/state_store.json"
        "Pal/Binaries/Win64/ue4ss/Mods/SmartUtilities/tools-*.json"
        "Pal/Binaries/Win64/ue4ss/Mods/shared/SmartUtilities_user.lua"
      ];
      permanent = "the mounts and tools in its slots, unless the author's removal steps empty them first";
      test = {
        hash = "sha256-/JG/uQSnzJ6CfK5WqTgmWxQSgLjaGdmpDVNieoRctVw=";
        build = "27405241";
        played = true;
      };
    };
    # Keys 5-8 take off or put back accessory slots 1-4, e.g. the Ring of Mercy; client-only per its author. Options in Pal/Saved/Mods.
    accessory-toggler = {
      name = "AccessoryToggler-2.6.2-19634.zip";
      hash = "sha256-spCFmdwEnCBPNr/8nu+bPw1fVgbhpCceytoZPCShhlk=";
      page = "https://www.nexusmods.com/palworld/mods/3873?tab=files&file_id=19634";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/AccessoryToggler";
      test = {
        hash = "sha256-spCFmdwEnCBPNr/8nu+bPw1fVgbhpCceytoZPCShhlk=";
        build = "27405241";
        played = false;
      };
    };
    # Ends the death screen's respawn wait by calling its own end-of-block function; client-side per its author.
    no-respawn-delay = {
      name = "ChickNomad_InstantRespawn-1.0.0-17132.zip";
      hash = "sha256-bqwmxzQYUZEpVGj09dnQTEHd3TPH57lCuEeL3TFKMeQ=";
      page = "https://www.nexusmods.com/palworld/mods/3919?tab=files&file_id=17132";
      side = "client";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      test = {
        hash = "sha256-bqwmxzQYUZEpVGj09dnQTEHd3TPH57lCuEeL3TFKMeQ=";
        build = "27405241";
        played = false;
      };
    };
    hd-map = {
      name = "HD_Map_X2_V7-15785.zip";
      hash = "sha256-gBUZ8rCzWFhkittNHhl81bwWXJ6vXCdvMKpom6ikPOU=";
      page = "https://www.nexusmods.com/palworld/mods/463?tab=files&file_id=15785";
      side = "client";
      type = "visual";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-gBUZ8rCzWFhkittNHhl81bwWXJ6vXCdvMKpom6ikPOU=";
        build = "27405241";
        played = false;
      };
    };
    better-night-light = {
      name = "Better_Night_Light_V2.6_Steam-15703.rar";
      hash = "sha256-/ah2xP3VWt6igCffP37ik+Z7lD0aq6WHqL//ghk8u7w=";
      page = "https://www.nexusmods.com/palworld/mods/550?tab=files&file_id=15703";
      side = "client";
      type = "visual";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-/ah2xP3VWt6igCffP37ik+Z7lD0aq6WHqL//ghk8u7w=";
        build = "27405241";
        played = false;
      };
    };
    enhanced-palworld-visuals = {
      name = "Enhanced_Palworld_Visuals__Epic_Plus_-1-1-33-1766144566.7z";
      hash = "sha256-wvEsbjWfUizC6+pH3K99l7oiMtpsE8gmOhVYt+NWnn0=";
      page = "https://www.nexusmods.com/palworld/mods/1?tab=files&file_id=13775";
      side = "client";
      type = "visual";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-wvEsbjWfUizC6+pH3K99l7oiMtpsE8gmOhVYt+NWnn0=";
        build = "27405241";
        played = false;
      };
    };
    # Hides the version text on the HUD; its author places it in Paks, not ~mods.
    clean-hud = {
      name = "CleanHUD-15730.zip";
      hash = "sha256-hgPAHr5xrw6YIBikl1HY4cutP01Vv9/pd+9XC+f2qZ0=";
      page = "https://www.nexusmods.com/palworld/mods/3608?tab=files&file_id=15730";
      side = "client";
      type = "visual";
      root = "CleanHUD";
      to = "Pal/Content/Paks";
      test = {
        hash = "sha256-hgPAHr5xrw6YIBikl1HY4cutP01Vv9/pd+9XC+f2qZ0=";
        build = "27405241";
        played = false;
      };
    };
    # Every option starts off, toggled by hotkey; the host checks placement, so solo only.
    no-building-restrictions = {
      name = "No_Building_Restrictions_-_UE4SS-26657.zip";
      hash = "sha256-NRFB5KDB3T4jymBPOOj0VnR+5NGSzw5zg8UW+0zQ+EQ=";
      page = "https://www.nexusmods.com/palworld/mods/186?tab=files&file_id=26657";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      test = {
        hash = "sha256-NRFB5KDB3T4jymBPOOj0VnR+5NGSzw5zg8UW+0zQ+EQ=";
        build = "27405241";
        played = false;
      };
    };
    # Drops inside a base merge into one stack.
    base-camp-item-stacker = {
      name = "Base_Camp_Item_Stacker_pak-26936.zip";
      hash = "sha256-XpV1+38CFA+lsaA5bGHedxl9wmKFj7vZKfhtp/7CCwU=";
      page = "https://www.nexusmods.com/palworld/mods/1999?tab=files&file_id=26936";
      side = "server";
      type = "qol";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-XpV1+38CFA+lsaA5bGHedxl9wmKFj7vZKfhtp/7CCwU=";
        build = "27405241";
        played = false;
      };
    };
    # A buildable fast-travel shrine.
    build-fast-travel-shrines = {
      name = "Build_Fast_Travel_Shrines_-_.pak_version-26937.zip";
      hash = "sha256-N+ycaFp2ElTp5y1EgOaUz0KLvw91jGHKf9cIaHF1HIs=";
      page = "https://www.nexusmods.com/palworld/mods/1938?tab=files&file_id=26937";
      side = "shared";
      type = "content";
      to = "Pal/Content/Paks/~mods";
      permanent = "the whole save once a shrine is built, since it needs the mod to load";
      test = {
        hash = "sha256-N+ycaFp2ElTp5y1EgOaUz0KLvw91jGHKf9cIaHF1HIs=";
        build = "27405241";
        played = false;
      };
    };
    # The salvage mini-game wins itself; magnets and loot stay vanilla. Replaces the mini-game's widget.
    auto-salvage = {
      name = "Auto_Salvage_-_Instant_Complete-27173.zip";
      hash = "sha256-47IDxBOxrCiLvlSj7qRvx0Op5UPOAl1LwUxDzD4IN/4=";
      page = "https://www.nexusmods.com/palworld/mods/6321?tab=files&file_id=27173";
      side = "client";
      type = "qol";
      root = "AutoSalvage";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-47IDxBOxrCiLvlSj7qRvx0Op5UPOAl1LwUxDzD4IN/4=";
        build = "27405241";
        played = true;
      };
    };
    # Ammo, bait, magnets, implants, slab fragments and wing cells become Key Items, weightless and out of the backpack; item data comes from the host.
    inventory-decluttered = {
      name = "InventoryDecluttered-1-24158.zip";
      hash = "sha256-kgpAeRh/KvsIgh9OXI+Qd9oz5zA6vRzQ56XP+eKHt5Y=";
      page = "https://www.nexusmods.com/palworld/mods/5584?tab=files&file_id=24158";
      side = "shared";
      type = "qol";
      requires = [ "palschema" ];
      # The archive nests the mod in a second copy of its own path.
      root = "PalSchema/mods/InventoryDecluttered/mods";
      to = "Pal/Binaries/Win64/ue4ss/Mods/PalSchema/mods";
      test = {
        hash = "sha256-kgpAeRh/KvsIgh9OXI+Qd9oz5zA6vRzQ56XP+eKHt5Y=";
        build = "27405241";
        played = true;
      };
    };
    # Chest Settings gain subcategories (seeds, souls, ammo) that hauling Pals, Quick Stack and Stow follow; host only.
    smart-storage = {
      name = "workshop-1623730-3849918457-1797994509.tar";
      hash = "sha256-CaX1N/JxKidiQr8ejZ6UBl4mIaSwr1VtFlW3I19d2VY=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3849918457";
      side = "server";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Scripts";
      to = "Pal/Binaries/Win64/ue4ss/Mods/SmartStorage/Scripts";
      test = {
        hash = "sha256-CaX1N/JxKidiQr8ejZ6UBl4mIaSwr1VtFlW3I19d2VY=";
        build = "27405241";
        played = true;
      };
    };
    # Its controller input widget and the filing cabinet's blueprint.
    smart-storage-paks = {
      name = "workshop-1623730-3849918457-1797994509.tar";
      hash = "sha256-CaX1N/JxKidiQr8ejZ6UBl4mIaSwr1VtFlW3I19d2VY=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3849918457";
      side = "shared";
      type = "qol";
      requires = [ "ue4ss" ];
      root = "Paks";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-CaX1N/JxKidiQr8ejZ6UBl4mIaSwr1VtFlW3I19d2VY=";
        build = "27405241";
        played = true;
      };
    };
    # A building with 240 slots for schematics, which crafting in its base can use.
    smart-storage-cabinet = {
      name = "workshop-1623730-3849918457-1797994509.tar";
      hash = "sha256-CaX1N/JxKidiQr8ejZ6UBl4mIaSwr1VtFlW3I19d2VY=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3849918457";
      side = "shared";
      type = "content";
      requires = [
        "palschema"
        "smart-storage-paks"
      ];
      root = "PalSchema";
      to = "Pal/Binaries/Win64/ue4ss/Mods/PalSchema/mods/SmartStorage";
      permanent = "every Schematic Filing Cabinet and the schematics in it, and possibly the save itself, unless all are emptied and dismantled first";
      test = {
        hash = "sha256-CaX1N/JxKidiQr8ejZ6UBl4mIaSwr1VtFlW3I19d2VY=";
        build = "27405241";
        played = false;
      };
    };
    smart-storage-enabled = {
      name = "enabled.txt";
      hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
      side = "server";
      type = "qol";
      requires = [ "smart-storage" ];
      to = "Pal/Binaries/Win64/ue4ss/Mods/SmartStorage";
      test = {
        hash = "sha256-47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=";
        build = "27405241";
        played = true;
      };
    };
    # Chests, plantations and Pal beds snap on top of each other; a re-upload for v1.1 whose DLL is byte-identical to the original's (Nexus 4515). The host checks placement.
    vertical-stacking = {
      name = "workshop-1623730-3860630626-1798001643.tar";
      hash = "sha256-UV68FqnReyMMfFY1bw54T2bsqRAypJ2LWLYQD8cTJ6I=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3860630626";
      side = "server";
      type = "qol";
      requires = [
        "ue4ss"
        "vertical-stacking-paks"
      ];
      root = "Scripts";
      to = "Pal/Binaries/Win64/ue4ss/Mods";
      test = {
        hash = "sha256-UV68FqnReyMMfFY1bw54T2bsqRAypJ2LWLYQD8cTJ6I=";
        build = "27405241";
        played = true;
      };
    };
    # The surfaces it snaps to, in replaced chest, plantation and bed blueprints.
    vertical-stacking-paks = {
      name = "workshop-1623730-3860630626-1798001643.tar";
      hash = "sha256-UV68FqnReyMMfFY1bw54T2bsqRAypJ2LWLYQD8cTJ6I=";
      page = "https://steamcommunity.com/sharedfiles/filedetails/?id=3860630626";
      side = "server";
      type = "qol";
      root = "Paks";
      to = "Pal/Content/Paks/~mods";
      test = {
        hash = "sha256-UV68FqnReyMMfFY1bw54T2bsqRAypJ2LWLYQD8cTJ6I=";
        build = "27405241";
        played = true;
      };
    };
  };
}
