local fake = require("fake")
local HIDE_KEY = "SHIFT+LEFT_MOUSE_BUTTON"
local dir = ...
local rules = require("rules")
local state = os.getenv("LOCALAPPDATA") .. "/Pal/Saved/OwnMod-RecipeHider-"

-- Manual choice, smart rules -> hidden.
for _, case in ipairs({
  { nil, true, true }, { nil, nil, false }, { "hide", nil, true }, { "hide", true, true },
  { "show", true, false }, { "show", nil, false }, { "junk", nil, false }, { "junk", true, true },
}) do
  assert(rules.hidden(case[1], case[2]) == case[3])
end

-- Recipe id, rarity -> family, with ids and rarities from the 1.1.1 tables.
for _, case in ipairs({
  { "ClothArmorHeat", 0, "ClothArmorHeat" }, { "ClothArmorHeat_5", 4, "ClothArmorHeat" },
  { "AssaultRifle_Default1", 0, "AssaultRifle_Default" }, { "AssaultRifle_Default5", 4, "AssaultRifle_Default" },
  { "HandGun_Default", 0, "HandGun_Default" }, { "HandGun_Default_2", 1, "HandGun_Default" },
  { "Head001_1", 0, "Head001" }, { "Head001_2", 1, "Head001" }, { "Octavia001_Armor_05", 4, "Octavia001_Armor" },
  { "YakushimaBlade004", 0, "YakushimaBlade004" }, { "YakushimaBlade005", 4, nil }, { "Spear_2", 0, nil },
  { "FishingRod_01_2", 0, nil }, { "DecalGun_3", 0, nil }, { "Shield_04", 2, nil }, { "Axe_Tier_02", 2, nil },
}) do
  assert(rules.family(case[1], case[2]) == case[3], case[1])
end

local function smart(recipes, counts, upgrades)
  local ids = {}
  for id in pairs(rules.smart(recipes, counts, upgrades or {})) do ids[#ids + 1] = id end
  table.sort(ids)
  return table.concat(ids, " ")
end
local bows = {
  { id = "Bow", family = "Bow", rarity = 0 }, { id = "Bow_3", family = "Bow", rarity = 2 },
  { id = "Bow_2", family = "Bow", rarity = 1 }, { id = "Gun", family = "Gun", rarity = 0 },
}
assert(smart(bows, {}) == "Bow Bow_2")
assert(smart({ bows[1], bows[4] }, { bow = 9 }) == "")
local line = { { "A1", "A2", "A3", "A4" } }
assert(smart({}, {}, line) == "")
assert(smart({}, { a1 = 1 }, line) == "A1")
assert(smart({}, { a3 = 1 }, line) == "A1 A2 A3")
assert(smart({}, { a1 = 1, a4 = 0 }, line) == "A1")
assert(smart({}, { a1 = 1 }, { "A1", 5, { 5, {}, true }, { "A1", "A2" } }) == "A1")

-- Kinds as the 1.1.1 item table has them; only the names matter to the mod.
local TYPES = {
  Essential = 54, Essential_UnlockPlayerFuture = 55, Glider = 57, Essential_PalGear = 65,
  Essential_AdditionalInventory = 66, Essential_Lamp = 69, MaterialIngot = 25, WeaponBow = 2, ArmorBody = 21,
  WeaponMelee = 1, ArmorHead = 20,
}
local GROUPS = { Weapon = 1, Armor = 3, Material = 5, Essential = 9, Glider = 10 }
local RARITY = { Bow_2 = 1, Bow_5 = 4, Head001_2 = 1, Octavia001_Armor_5 = 4, Ore_2 = 1, Pickaxe_Tier_01 = 1, Pickaxe_Tier_02 = 2 }
local ITEMS = {
  AdditionalInventory_001 = "Essential_AdditionalInventory", AdditionalInventory_002 = "Essential_AdditionalInventory",
  SkillUnlock_Boar = "Essential_PalGear", Lantern = "Essential_Lamp", AutoMealPouch_Tier1 = "Essential_UnlockPlayerFuture",
  Bow_2 = "WeaponBow", Bow_5 = "WeaponBow", Head001 = "ArmorHead", Head001_2 = "ArmorHead",
  Octavia001_Armor = "ArmorBody", Octavia001_Armor_5 = "ArmorBody", Ore = "MaterialIngot", Ore_2 = "MaterialIngot",
  Pickaxe_Tier_00 = "WeaponMelee", Pickaxe_Tier_01 = "WeaponMelee", Pickaxe_Tier_02 = "WeaponMelee",
  CopperIngot = "MaterialIngot", Bow = "WeaponBow", ClothArmor = "ArmorBody", Glider_Old = "Glider", FishingBait_1 = "Essential",
}
local ORDER = {
  "CopperIngot", "AdditionalInventory_001", "Bow", "AdditionalInventory_002", "ClothArmor", "SkillUnlock_Boar",
  "Lantern", "Glider_Old", "AutoMealPouch_Tier1", "FishingBait_1", "Pal_crystal_S_2",
}
local BENCH =
  "/Game/Pal/Blueprint/UI/UserInterface/IngameMenu/WBP_IngameMenu_WorkSpace.WBP_IngameMenu_WorkSpace_C"
local SHOWN = "BndEvt__WBP_IngameMenu_WorkSpace_CommonTileView_146_K2Node_ComponentBoundEvent_6_"
  .. "OnListEntryInitializedDynamic__DelegateSignature"

local crafted, world, call, recordFails

local function healthy()
  crafted = { additionalinventory_001 = 1, SkillUnlock_Boar = 2, CopperIngot = 500, Bow = 1, ClothArmor = 1, FishingBait_1 = 9 }
  world, recordFails = "0123ABCD", false
  fake.objects["/Script/Pal.EPalItemTypeB"] = fake.enum("EPalItemTypeB", TYPES)
  fake.objects["/Script/Pal.EPalItemTypeA"] = fake.enum("EPalItemTypeA", GROUPS)
  fake.objects["/Script/Engine.Default__GameplayStatics"] = fake.object({
    GetGameState = function() return { GetWorldSaveDirectoryName = function() return fake.name(world) end } end,
    GetGameInstance = function() return { GetSelectedWorldSaveDirectoryName = function() return "" end } end,
  })
  fake.objects["/Script/Pal.Default__PalUtility"] = fake.object({
    GetItemIDManager = function()
      return fake.object({
        GetStaticItemData = function(_, name)
          local kind = ITEMS[name:ToString()]
          if not kind then return nil end
          return fake.object({
            TypeA = GROUPS[kind:match("^%u%l+")],
            TypeB = TYPES[kind],
            Rarity = RARITY[name:ToString()] or 0,
          })
        end,
      })
    end,
  })
end

local function start()
  fake.load(dir)
  call = fake.class(BENCH, {
    Setup = function(menu) menu:RefleshFIltering() end,
    RefleshFIltering = function(menu)
      local items = {}
      for _, id in ipairs(menu.category or ORDER) do items[#items + 1] = { RecipeID = fake.name(id) } end
      menu.CommonTileView_146.items = items
    end,
    Destruct = function() end,
    OnHoveredRecipeSlot = function() end,
    OnUnhoveredRecipeSlot = function() end,
    [SHOWN] = function(_, item, tile) tile.RecipeID = item.RecipeID end,
  })
end

local function openBench()
  local menu
  local list = fake.object({
    items = {},
    GetNumItems = function(self) return #self.items end,
    GetItemAt = function(self, index) return assert(self.items[index + 1]) end,
    RemoveItem = function(self, item)
      for index, other in ipairs(self.items) do
        if other == item then return table.remove(self.items, index) end
      end
      error("removed an item twice")
    end,
  })
  menu = fake.object({
    CommonTileView_146 = list,
    PalEditableTextBox_Search = { HasKeyboardFocus = function() return menu.typing == true end },
    GetOwningPlayer = function()
      return { PlayerState = { GetRecordData = function()
        assert(not recordFails, "no record")
        local entries = {}
        for id, count in pairs(crafted) do entries[#entries + 1] = { Key = fake.name(id), Value = count } end
        return { CraftItemCount = { Items = fake.array(entries) } }
      end } }
    end,
    RefleshFIltering = function(self) call("RefleshFIltering", self) end,
  })
  call("Setup", menu)
  return menu
end

local function shown(menu)
  local ids = {}
  for _, item in ipairs(menu.CommonTileView_146.items) do ids[#ids + 1] = item.RecipeID:ToString() end
  return table.concat(ids, " ")
end

local function without(...)
  local gone, ids = {}, {}
  for _, id in ipairs({ ... }) do gone[id] = true end
  for _, id in ipairs(ORDER) do
    if not gone[id] then ids[#ids + 1] = id end
  end
  return table.concat(ids, " ")
end

local function expect(menu, wanted)
  local got = shown(menu)
  if got ~= wanted then error("\n  shown    " .. got .. "\n  expected " .. wanted, 2) end
end

local function tileFor(menu, id, tile)
  tile = tile or fake.object({ SetColorAndOpacity = function(self, colour) self.alpha = colour.A end })
  for _, item in ipairs(menu.CommonTileView_146.items) do
    if item.RecipeID:ToString() == id then
      call(SHOWN, menu, item, tile)
      return tile
    end
  end
  error(id .. " isn't listed", 2)
end

local function pointAndPress(menu, id)
  local tile = tileFor(menu, id)
  call("OnHoveredRecipeSlot", menu, tile)
  fake.press(HIDE_KEY)
  return tile
end

-- Smart mode hides crafted one-time items alone and keeps the game's order.
healthy()
start()
fake.press(HIDE_KEY)
fake.press("SHIFT+F10")
assert(fake.queued == 0, "a key press queued work with no bench open")
local SMART = { "AdditionalInventory_001", "SkillUnlock_Boar" }
local menu = openBench()
expect(menu, without(table.unpack(SMART)))
crafted.Lantern = 1
menu:RefleshFIltering()
expect(menu, without("AdditionalInventory_001", "SkillUnlock_Boar", "Lantern"))
crafted.Lantern = nil
menu.category = { "Bow", "SkillUnlock_Boar", "CopperIngot" }
menu:RefleshFIltering()
expect(menu, "Bow CopperIngot")
menu.category = nil
menu:RefleshFIltering()

-- Manual hide; a second press with the mouse still changes nothing.
local lingering = pointAndPress(menu, "Bow")
fake.press(HIDE_KEY)
call("OnHoveredRecipeSlot", menu, lingering)
fake.press(HIDE_KEY)
expect(menu, without("Bow", table.unpack(SMART)))

-- Nothing pointed at, or typing in the search box, is ignored.
local tile = tileFor(menu, "ClothArmor")
call("OnHoveredRecipeSlot", menu, tile)
call("OnUnhoveredRecipeSlot", menu, tile)
fake.press(HIDE_KEY)
call("OnHoveredRecipeSlot", menu, tile)
call("OnUnhoveredRecipeSlot", menu, tile)
menu.typing = true
fake.press("SHIFT+F10")
expect(menu, without("Bow", table.unpack(SMART)))
-- A click counts even with the cursor left in the search box.
pointAndPress(menu, "ClothArmor")
expect(menu, without("Bow", "ClothArmor", table.unpack(SMART)))
menu.typing = false
fake.press("SHIFT+F10")
pointAndPress(menu, "ClothArmor")
fake.press("SHIFT+F10")
expect(menu, without("Bow", table.unpack(SMART)))

-- Showing lists everything in order, tints the hidden, and unhides on the same key.
fake.press("SHIFT+F10")
expect(menu, without())
local bag, ingot = tileFor(menu, "AdditionalInventory_001"), tileFor(menu, "CopperIngot")
assert(bag.alpha < 1 and ingot.alpha == nil)
tileFor(menu, "CopperIngot", bag)
assert(bag.alpha == 1, "a reused tile kept its tint")
assert(pointAndPress(menu, "SkillUnlock_Boar").alpha == 1)
assert(pointAndPress(menu, "Bow").alpha == 1)
assert(pointAndPress(menu, "Lantern").alpha < 1)
local leftTinted = tileFor(menu, "AdditionalInventory_001")
fake.press("SHIFT+F10")
expect(menu, without("AdditionalInventory_001", "Lantern"))
tileFor(menu, "CopperIngot", leftTinted)
assert(leftTinted.alpha == 1)

-- Showing ends with the bench, and choices outlive a restart, also against the smart rule.
fake.press("SHIFT+F10")
call("Destruct", menu)
fake.queued = 0
fake.press("SHIFT+F10")
assert(fake.queued == 0)
expect(openBench(), without("AdditionalInventory_001", "Lantern"))
start()
menu = openBench()
expect(menu, without("AdditionalInventory_001", "Lantern"))

-- A bench destroyed without Destruct is dropped, not touched.
menu.destroy()
fake.queued = 0
fake.press("SHIFT+F10")
fake.press(HIDE_KEY)
assert(fake.queued == 1 and fake.logged("is off") == 0)

-- Another world has its own choices; one with no id still works.
world = "FFFF"
expect(openBench(), without(table.unpack(SMART)))
world = ""
menu = openBench()
pointAndPress(menu, "Bow")
assert(fake.read(state .. "unknown.txt"):find("Bow\thide", 1, true))

-- A corrupt state file falls back to the one before it, then to none.
world = "0123ABCD"
fake.write(state .. "0123ABCD.txt", "own-mod-state 1\nCopperIngot\thide\n")
start()
menu = openBench()
assert(shown(menu):find("CopperIngot", 1, true) and fake.logged("previous version") == 1)
fake.write(state .. "0123ABCD.txt", "\0")
fake.write(state .. "0123ABCD.txt.bak", "\0")
start()
expect(openBench(), without(table.unpack(SMART)))
assert(fake.logged("starting empty") == 1)

-- Whatever the game stops answering, every recipe stays and the reason is logged once; manual hiding still works.
local breaks = {
  record = function() recordFails = true end,
  enum = function() fake.objects["/Script/Pal.EPalItemTypeB"] = nil end,
  items = function() fake.objects["/Script/Pal.Default__PalUtility"] = nil end,
}
for name, breakIt in pairs(breaks) do
  world = "broken" .. name
  healthy()
  world = "broken" .. name
  breakIt()
  start()
  menu = openBench()
  expect(menu, without())
  menu:RefleshFIltering()
  assert(fake.logged("automatic hiding is off") == 1, name)
  pointAndPress(menu, "Bow")
  expect(menu, without("Bow"))
end

-- Only the highest listed rarity shows, unless a lower one is brought back; crafting a tool leaves the better ones.
healthy()
world = "tiers"
start()
menu = openBench()
menu.category = {
  "Ore", "Ore_2", "Octavia001_Armor", "Octavia001_Armor_05", "Bow", "Bow_2", "Bow_5", "Head001_1", "Head001_2", "Glider_Old", "Pickaxe_Tier_00", "Pickaxe_Tier_01", "Pickaxe_Tier_02",
}
menu:RefleshFIltering()
expect(menu, "Ore Ore_2 Octavia001_Armor_05 Bow_5 Head001_2 Glider_Old Pickaxe_Tier_00 Pickaxe_Tier_01 Pickaxe_Tier_02")
crafted.Pickaxe_Tier_01, crafted.Glider_Old = 1, 1
menu:RefleshFIltering()
expect(menu, "Ore Ore_2 Octavia001_Armor_05 Bow_5 Head001_2 Pickaxe_Tier_02")
fake.press("SHIFT+F10")
pointAndPress(menu, "Bow_2")
pointAndPress(menu, "Pickaxe_Tier_00")
fake.press("SHIFT+F10")
expect(menu, "Ore Ore_2 Octavia001_Armor_05 Bow_2 Bow_5 Head001_2 Pickaxe_Tier_00 Pickaxe_Tier_02")

-- With a keyboard bind, typing in the search box doesn't hide.
healthy()
world = "keyboard"
local shipped = fake.read(dir .. "/config.lua")
fake.write(dir .. "/config.lua", (shipped:gsub("SHIFT%+LEFT_MOUSE_BUTTON", "SHIFT+F9")))
start()
fake.write(dir .. "/config.lua", shipped)
menu = openBench()
call("OnHoveredRecipeSlot", menu, tileFor(menu, "Bow"))
menu.typing = true
fake.press("SHIFT+F9")
expect(menu, without(table.unpack(SMART)))
menu.typing = false
fake.press("SHIFT+F9")
expect(menu, without("Bow", table.unpack(SMART)))

-- With smart off only manual choices hide.
healthy()
local config = fake.read(dir .. "/config.lua")
fake.write(dir .. "/config.lua", (config:gsub("smart = true", "smart = false")))
start()
world = "manual"
menu = openBench()
expect(menu, without())
pointAndPress(menu, "Bow")
expect(menu, without("Bow"))
fake.write(dir .. "/config.lua", config)

-- A list that can't be read is left whole.
healthy()
start()
menu = openBench()
menu.CommonTileView_146.GetItemAt = nil
menu:RefleshFIltering()
expect(menu, without())
assert(fake.logged("] hiding is off") == 1)

-- A build lacking one hooked function loses only the part that needs it, told on screen.
for name, part in pairs({ [SHOWN] = "tinting hidden recipes", Destruct = "using the hide and show keys" }) do
  healthy()
  fake.title()
  fake.objects[BENCH .. ":" .. name] = nil
  fake.load(dir)
  world = "lacking" .. part
  local functions = {
    Setup = function() end, RefleshFIltering = function() end, Destruct = function() end,
    OnHoveredRecipeSlot = function() end, OnUnhoveredRecipeSlot = function() end, [SHOWN] = function() end,
  }
  functions[name] = nil
  call = fake.class(BENCH, functions)
  assert(fake.logged("is off") == 0, "judged a class that may still be loading")
  fake.settle()
  fake.enterWorld()
  fake.settle()
  assert(#fake.banners == 1 and fake.banners[1] == "Recipe Hider: " .. part .. " is off, the game changed", part)
  fake.queued = 0
  menu = openBench()
  fake.press(HIDE_KEY)
  assert(fake.queued == (name == "Destruct" and 0 or 1), "a key of a part that is off queued work")
end

-- An item kind the game dropped takes only itself along.
healthy()
world = "kinds"
local kinds = {}
for kind, value in pairs(TYPES) do kinds[kind] = kind ~= "Essential_Lamp" and value or nil end
fake.objects["/Script/Pal.EPalItemTypeB"] = fake.enum("EPalItemTypeB", kinds)
start()
menu = openBench()
expect(menu, without(table.unpack(SMART)))
assert(fake.logged("hiding some one-time items is off: no item kind Essential_Lamp") == 1)

-- Without the weapon and armor groups only the rarity rule goes.
fake.objects["/Script/Pal.EPalItemTypeA"] = fake.enum("EPalItemTypeA", { Material = 5 })
start()
expect(openBench(), without(table.unpack(SMART)))
assert(fake.logged("hiding lower rarities is off") == 1 and fake.logged("automatic hiding is off") == 0)

-- A part that broke doesn't keep the keys queueing once the bench closes.
healthy()
start()
menu = openBench()
call("OnHoveredRecipeSlot", menu, fake.object())
fake.press(HIDE_KEY)
assert(fake.logged("hiding by hand is off") == 1)
call("Destruct", menu)
fake.queued = 0
fake.press("SHIFT+F10")
assert(fake.queued == 0)

-- An edit counts from the next bench, a broken file changes nothing, and the keys wait for a restart.
healthy()
world = "live"
start()
local function edit(from, to)
  local text, count = shipped:gsub(from, to)
  assert(count == 1, from)
  fake.write(dir .. "/config.lua", text)
end
local function reopen()
  call("Destruct", menu)
  menu = openBench()
  return menu
end
menu = openBench()
edit("smart = true", "smart = false")
menu:RefleshFIltering()
expect(menu, without(table.unpack(SMART)))
expect(reopen(), without())
fake.write(dir .. "/config.lua", shipped:sub(1, 200))
expect(reopen(), without())
assert(fake.logged("config.lua can't be read") == 1 and fake.logged("is off") == 0)
edit('    "Essential_PalGear",[^\n]*\n', "")
expect(reopen(), without("AdditionalInventory_001"))
edit("highestRarity = true", "highestRarity = false")
reopen().category = { "Bow", "Bow_2" }
menu:RefleshFIltering()
expect(menu, "Bow Bow_2")
edit("SHIFT%+LEFT_MOUSE_BUTTON", "SHIFT+F9")
reopen()
assert(not fake.binds["SHIFT+F9"])
pointAndPress(menu, "Bow")
expect(menu, without("Bow", table.unpack(SMART)))
fake.write(dir .. "/config.lua", shipped)
