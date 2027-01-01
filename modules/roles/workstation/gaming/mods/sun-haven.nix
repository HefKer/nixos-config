# Mod list for Sun Haven (ADR 0016); entries are what `mod fetch` prints, plus side, type, requires and where they land.
{
  appId = "1432860";
  title = "Sun Haven";
  install = "Sun Haven";
  # Patch 3.1.3b; another installed buildid launches vanilla.
  build = "24721658";
  # BepInEx starts as a proxy winhttp.dll, which Wine would take from its builtins.
  app.dllOverrides.winhttp = "n,b";
  roots = [
    "winhttp.dll"
    "doorstop_config.ini"
    "BepInEx"
  ];

  # Mod settings and EasyNav's waypoints, kept when a stale writable dir is cleared and backed up.
  settings = [ "BepInEx/config/*" ];
  # Every selection plays the vanilla saves: no mod here costs a world anything when it goes.
  config = [
    "drive_c/users/steamuser/AppData/LocalLow/Pixel Sprout Studios/Sun Haven/Saves/*.save"
    "drive_c/users/steamuser/AppData/LocalLow/Pixel Sprout Studios/Sun Haven/Settings/*"
    "drive_c/users/steamuser/AppData/LocalLow/Pixel Sprout Studios/Sun Haven/GiftNotes/*"
    "drive_c/users/steamuser/AppData/LocalLow/Pixel Sprout Studios/Sun Haven/TrackAnything/*"
    "drive_c/users/steamuser/AppData/LocalLow/Pixel Sprout Studios/Sun Haven/TrackAnythingSigns/*"
    "drive_c/users/steamuser/AppData/LocalLow/Pixel Sprout Studios/Sun Haven/WhatToDo/*"
  ];
  loadTest = {
    log = "BepInEx/LogOutput.log";
    ready = "\\[SceneSettingsManager\\] Finished preloading";
  };

  default = "solo";
  selections =
    let
      types = [
        "visual"
        "performance"
        "qol"
        "fix"
      ];
    in
    {
      solo = {
        inherit types;
        sides = [
          "client"
          "shared"
        ];
      };
      # Joining a world whose players don't have the shared mods.
      online = {
        inherit types;
        sides = [ "client" ];
      };
    };

  mods = {
    bepinex = {
      name = "01._BepInEx_-_Windows-Wine-Proton-30-5-4-23-5-1775034668.7z";
      hash = "sha256-2kt16rOzPtCKolY0Z+enT3CBlFMaCmQK03dEw4SDz7g=";
      page = "https://www.nexusmods.com/sunhaven/mods/30?tab=files&file_id=1558";
      side = "client";
      type = "library";
    };
    # The loader pack bundles an older copy.
    keep-alive = {
      name = "KeepAlive-0.1.4.zip";
      hash = "sha256-wKEujHHvuIri7yZM8z82pk1Jpg8Mq27ooM0Gy23fyA8=";
      page = "https://www.nexusmods.com/sunhaven/mods/31?tab=files&file_id=1735";
      side = "client";
      type = "library";
      requires = [ "bepinex" ];
      root = "KeepAlive";
      to = "BepInEx/plugins";
      overrides = [ "bepinex" ];
    };
    # Crafting search, one-click museum donations and museum tooltips; every player in a world needs it.
    hiccups-qol-fixes = {
      name = "hiccup-HiccupsQOLFixes-1.2.1.zip";
      hash = "sha256-F9KMjX5N1OR3Fd+7QREZEH7pc02ARXzHor2/SHELEvk=";
      url = "https://thunderstore.io/package/download/hiccup/HiccupsQOLFixes/1.2.1/";
      page = "https://thunderstore.io/package/hiccup/HiccupsQOLFixes/";
      side = "shared";
      type = "qol";
      requires = [ "bepinex" ];
      root = "BepInEx";
      to = "BepInEx";
    };
    # Trees hold their normal fruit: stored fruit would be lost without the mod.
    hiccups-qol-fixes-settings = {
      name = "com.hiccups.sunhaven.qolfixes.cfg";
      hash = "sha256-VC9+uE6qFGkEDrkL2bh9bp7Ss3rBYp692/twoA40moQ=";
      side = "shared";
      type = "qol";
      requires = [ "hiccups-qol-fixes" ];
      to = "BepInEx/config";
    };
    # Continue button, quit to desktop, taller quest tracker.
    easy-living = {
      name = "EasyLiving-0.2.3.zip";
      hash = "sha256-wHW9JrZ18cq+RPPNdDul1QMCWfDNeqaluotdXtBOBHM=";
      page = "https://www.nexusmods.com/sunhaven/mods/37?tab=files&file_id=1683";
      side = "client";
      type = "qol";
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Its speed boost and regeneration are on by default; its crafting filter would override what HiccupsQOLFixes remembers per station.
    easy-living-settings = {
      name = "p1xel8ted.sunhaven.easyliving.cfg";
      hash = "sha256-9ueBMUG4pd3gMx8o7Tqjm1n+0+bhI/Q95BweI3hZylY=";
      side = "client";
      type = "qol";
      requires = [ "easy-living" ];
      to = "BepInEx/config";
    };
    # Right click with the rod lists the fish here and their odds.
    catchable-fish-info = {
      name = "Catchable_Fish-115-1-2-1766961774.zip";
      hash = "sha256-fsretuSGXJE5lulJfBfq3UXjo5VLyWqTRX2yh+sZ+KE=";
      page = "https://www.nexusmods.com/sunhaven/mods/115?tab=files&file_id=1405";
      side = "client";
      type = "qol";
      requires = [ "bepinex" ];
      to = "BepInEx/plugins";
    };
    # Ctrl+click an item lists what it is used for.
    craftable-items-info = {
      name = "Craftable_Items_Info-206-1-2-1766961839.zip";
      hash = "sha256-l5QjvHTXH4FYq4RFssukFXLml4FtZYNbdCiY2UYgBns=";
      page = "https://www.nexusmods.com/sunhaven/mods/206?tab=files&file_id=1406";
      side = "client";
      type = "qol";
      requires = [ "bepinex" ];
      to = "BepInEx/plugins";
    };
    # Left Shift mounts and dismounts.
    quick-mount = {
      name = "Quick_Mount-86-1-1-2-1718474862.zip";
      hash = "sha256-P43KWrUBg2w3sx/MnuVfeNg2lFgB6ZSBY3I4LJVIve4=";
      page = "https://www.nexusmods.com/sunhaven/mods/86?tab=files&file_id=775";
      side = "client";
      type = "qol";
      requires = [ "bepinex" ];
      to = "BepInEx/plugins";
    };
    # The end-of-day screen no longer hangs after Esc at night.
    stuck-night-fix = {
      name = "Stuck_Night_Fix_1.0.0-1857.zip";
      hash = "sha256-2fBWihpED1u7Ww+JPhc55Kxb/Nr/ECVuAVlxWT5RjaU=";
      page = "https://www.nexusmods.com/sunhaven/mods/584?tab=files&file_id=1857";
      side = "client";
      type = "fix";
      requires = [ "bepinex" ];
    };
    # Swaps to the tool for what the cursor is on; off on farm tiles and near enemies.
    auto-tools = {
      name = "AutoTools-0.2.1.zip";
      hash = "sha256-midkj9lezxC+8VFspyzGE5iM1NGfrC++LL0lrPuOi+g=";
      page = "https://www.nexusmods.com/sunhaven/mods/199?tab=files&file_id=1682";
      side = "client";
      type = "qol";
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Right click on the map sets a waypoint with an arrow to it.
    easy-nav = {
      name = "EasyNav.dll-492-1-2-0-1770063921.rar";
      hash = "sha256-fSRGT1tHwCyhn1k0H5jZCLUeeITk/iBIpOeBZapH3B0=";
      page = "https://www.nexusmods.com/sunhaven/mods/492?tab=files&file_id=1473";
      side = "client";
      type = "qol";
      requires = [ "bepinex" ];
      to = "BepInEx/plugins";
    };
    # Quests take what the bag lacks from any chest.
    quest-chest-delivery = {
      name = "QuestChestDelivery-1786.zip";
      hash = "sha256-Gn/jA8WC8bDBb9t/Fefy/aJKWvXzZ2Vwu7QtUbfB6OU=";
      page = "https://www.nexusmods.com/sunhaven/mods/548?tab=files&file_id=1786";
      side = "client";
      type = "qol";
      requires = [ "bepinex" ];
      to = "BepInEx/plugins";
    };
    # Its pop-up for items taken is Chinese in every language; hand-in-anywhere has the button for the log.
    quest-chest-delivery-settings = {
      name = "sunhaven.questchestdelivery.cfg";
      hash = "sha256-dxKyZm7W+mGFH4d6RQv8H8/bbiMAL1jF9louGyRMs8I=";
      side = "client";
      type = "qol";
      requires = [ "quest-chest-delivery" ];
      to = "BepInEx/config";
    };
    # Petting or feeding one animal cares for all around the player, with feed from the chests of every farm.
    animal-care = {
      own = "AnimalCare";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # A chest named Terminal browses every farm's chests, takes from them, stashes the bag and sells what is over what to keep; amounts set by hand are remembered beside the saves.
    chest-terminal = {
      own = "ChestTerminal";
      side = "client";
      type = "qol";
      # What the museum still needs comes from Item Marks: without it nothing counts as safe to sell.
      requires = [
        "bepinex"
        "item-marks"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Crafting, repairs and shops that take items use the chests of every farm, with a switch per farm in crafting and chest windows; far ones not online.
    craft-from-any-farm = {
      own = "CraftFromAnyFarm";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Dry crops stand on blue with the watering can in hand, ripe ones on gold with a scythe.
    crop-marks = {
      own = "CropMarks";
      side = "client";
      type = "qol";
      # It finds the crops from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # One window with every recipe the player can know of: crafts it at a station around the player or on another farm of theirs, lists what all of those are making and takes out what is done. It writes far stations to the save.
    crafting-book = {
      own = "CraftingBook";
      side = "client";
      type = "qol";
      # Its search waits for a pause in typing on an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Finished crafts, bonuses included, and what bee boxes, nets and other machines made go into chests nearby.
    crafts-to-chest = {
      own = "CraftsToChest";
      side = "client";
      type = "qol";
      # It looks for finished crafts from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # What each farm needs today, as a card among the tracked quests; what goes out of season; what sleeping now would miss.
    farm-rounds = {
      own = "FarmRounds";
      side = "client";
      type = "qol";
      # It counts from an object the game destroys without Keep Alive. What is needed and the way there come from our other mods, when they are there.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # What each NPC likes, as far as gifts and their home told, in the relationships tab, with who can still get a gift today; birthdays among the tracked quests.
    gift-notes = {
      own = "GiftNotes";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # A Hand in button in the quest log for finished board and side quests.
    hand-in-anywhere = {
      own = "HandInAnywhere";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Small marks on item icons: needed by the museum, by a quest, a food not eaten yet, or liked by someone; tooltips name the quests, people and how many each farm's chests hold, and no longer say "Already donated"; an arrow points at chests holding the item. A coin marks what is safe to sell, by Chest Terminal.
    item-marks = {
      own = "ItemMarks";
      side = "client";
      type = "qol";
      # It looks up what is needed from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Right-clicking a mine key in the bag opens the floor's gate and rides on to the next floor; a floor drops more than one rusty key, and they stay in the bag.
    mine-keys-anywhere = {
      own = "MineKeysAnywhere";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # A Guide me button in the quest log: an arrow leads to the NPC, shop or place the quest needs next, or it says how to get the item.
    quest-guide = {
      own = "QuestGuide";
      side = "client";
      type = "qol";
      # Its arrow is kept up to date from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # The quest list shows what each quest still needs, and turns green once it can be handed in.
    quest-overview = {
      own = "QuestOverview";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # How long the crafting queue takes: in all beside its progress bar, per item in its tooltip.
    queue-times = {
      own = "QueueTimes";
      side = "client";
      type = "qol";
      # It counts down from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Crafting lists leave out stations, tools and furniture already owned and what is hidden by hand; what is tracked or makeable comes first.
    recipe-hider = {
      own = "RecipeHider";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # The ground each placed scarecrow covers, outlined, and filled in while planting.
    scarecrow-range = {
      own = "ScarecrowRange";
      side = "client";
      type = "qol";
      # It finds the scarecrows from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Harvesting a crop that gives only once plants the same seed again, from the bag or any chest.
    replant = {
      own = "Replant";
      side = "client";
      type = "qol";
      # It plants a frame after the harvest, from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Tools swing two and a half times as fast, and picking a mine floor skips the cart ride.
    shorter-animations = {
      own = "ShorterAnimations";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    split-crafts = {
      own = "SplitCrafts";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Repairs, sleeping Snaccoons and recipes as entries in the quest log, with what they take; never in the save.
    track-anything = {
      own = "TrackAnything";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # A page with everything worth doing now, each addable to the quest log. Its lines come from the mods above.
    what-to-do = {
      own = "WhatToDo";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Jumping again after a dash flies, for mana.
    dash-flight = {
      own = "DashFlight";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Skill points reserved ahead are spent by themselves at the next level up.
    skill-plan = {
      own = "SkillPlan";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Dry crops beside you are watered as you pass, from the can in the bag.
    walk-by-watering = {
      own = "WalkByWatering";
      side = "client";
      type = "qol";
      # It looks around from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Low on health or mana, you eat a spare food from the bag.
    auto-eat = {
      own = "AutoEat";
      side = "client";
      type = "qol";
      # It watches your health from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # H takes you to your farm, and back to where you were.
    warp-home = {
      own = "WarpHome";
      side = "client";
      type = "qol";
      # It listens for its key from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Fish come to the bobber, needed ones first, and are caught without waiting; the line goes out again by itself.
    easy-fishing = {
      own = "EasyFishing";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Crushing Blow's splash damage goes to ores anywhere, then to pots, then to the farthest stones.
    smart-crushing-blow = {
      own = "SmartCrushingBlow";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # What rocks and trees drop lands in the bag.
    straight-to-bag = {
      own = "StraightToBag";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # A quest's choice of rewards is made for you, unless it is a matter of taste.
    reward-picker = {
      own = "RewardPicker";
      side = "client";
      type = "qol";
      # Without Keep Alive only its on-screen failure message is lost.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
    # Forage is picked up as you pass, without a key or a stop.
    walk-by-foraging = {
      own = "WalkByForaging";
      side = "client";
      type = "qol";
      # It looks around from an object the game destroys without Keep Alive.
      requires = [
        "bepinex"
        "keep-alive"
      ];
      to = "BepInEx/plugins";
    };
  };
}
