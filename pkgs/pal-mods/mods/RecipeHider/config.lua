-- A change here shows the next time a bench opens; the two keys need a game restart.
return {
  -- Hide recipes on its own, by the three rules below.
  smart = true,

  -- Hide or unhide the recipe under the mouse, for good in this world. Needs a restart.
  hideKey = "SHIFT+LEFT_MOUSE_BUTTON",

  -- Show every hidden recipe, tinted, until pressed again or the bench is closed. Needs a restart.
  showKey = "SHIFT+F10",

  -- Rule 1: once crafted, one is enough. The game's own item kinds (EPalItemTypeB) that you keep forever.
  oneTime = {
    "Essential_AdditionalInventory", -- bags
    "Essential_PalGear", -- saddles and other Pal gear
    "Essential_Lamp", -- lanterns
    "Essential_UnlockPlayerFuture", -- feed bags, lockpicking tools, weapon slots
  },

  -- Rule 2: of a weapon or armor listed in several rarities, only the highest shows.
  highestRarity = true,

  -- Rule 3: crafting one hides it and everything before it on its line, so only better ones show.
  upgrades = {
    { "Axe_Tier_00", "Axe_Tier_01", "Axe_Tier_02", "Axe_Steal" },
    -- The last is the Plasma Multicutter.
    { "Pickaxe_Tier_00", "Pickaxe_Tier_01", "Pickaxe_Tier_02", "Pickaxe_Steal", "LaserMiningTool" },
    -- Stone, Metal and Refined Metal Spear.
    { "Spear", "Spear_2", "Spear_3" },
    -- Wooden Club, Bat.
    { "Bat", "Bat2" },
    { "Glider_Old", "Glider_Good", "Glider_Super", "Glider_Tera", "WingGlider" },
    { "GrapplingGun", "GrapplingGun2", "GrapplingGun3", "GrapplingGun4", "GrapplingGun5" },
    { "Shield_01", "Shield_02", "Shield_03", "Shield_04", "Shield_Ultra", "Shield_SF", "Shield_07" },
    { "FishingRod_01_1", "FishingRod_01_2", "FishingRod_02_1", "FishingRod_02_2", "FishingRod_03_1", "FishingRod_03_2" },
    -- Double, then triple: jump boots and air dash boots.
    { "Accessory_JumpCount_Increase1", "Accessory_JumpCount_Increase2" },
    { "Accessory_AirDash1", "Accessory_AirDash2", "Accessory_AirDash3" },
  },
}
