local fake = require("fake")
local dir = ...
local rules = require("rules")
local state = os.getenv("LOCALAPPDATA") .. "/Pal/Saved/OwnMod-RecipeHider-"

-- Manual choice, one-time, times crafted -> hidden.
for _, case in ipairs({
  { nil, true, 1, true },
  { nil, true, 0, false },
  { nil, true, nil, false },
  { nil, false, 99, false },
  { nil, nil, 99, false },
  { "hide", false, 0, true },
  { "hide", true, 0, true },
  { "show", true, 5, false },
  { "show", false, 0, false },
  { "junk", false, 1, false },
}) do
  assert(rules.hidden(case[1], case[2], case[3]) == case[4])
end

-- Kinds as the 1.1.1 item table has them; only the names matter to the mod.
local TYPES = {
  Essential = 54, Essential_UnlockPlayerFuture = 55, Glider = 57, Essential_PalGear = 65,
  Essential_AdditionalInventory = 66, Essential_Lamp = 69, MaterialIngot = 25, WeaponBow = 2, ArmorBody = 21,
}
local ITEMS = {
  AdditionalInventory_001 = "Essential_AdditionalInventory", AdditionalInventory_002 = "Essential_AdditionalInventory",
  SkillUnlock_Boar = "Essential_PalGear", Lantern = "Essential_Lamp", AutoMealPouch_Tier1 = "Essential_UnlockPlayerFuture",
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
  crafted = { additionalinventory_001 = 1, SkillUnlock_Boar = 2, CopperIngot = 500, Bow = 1, ClothArmor = 1, Glider_Old = 1, FishingBait_1 = 9 }
  world, recordFails = "0123ABCD", false
  fake.objects["/Script/Pal.EPalItemTypeB"] = fake.enum("EPalItemTypeB", TYPES)
  fake.objects["/Script/Engine.Default__GameplayStatics"] = fake.object({
    GetGameState = function() return { GetWorldSaveDirectoryName = function() return fake.name(world) end } end,
    GetGameInstance = function() return { GetSelectedWorldSaveDirectoryName = function() return "" end } end,
  })
  fake.objects["/Script/Pal.Default__PalUtility"] = fake.object({
    GetItemIDManager = function()
      return fake.object({
        GetStaticItemData = function(_, name)
          local kind = ITEMS[name:ToString()]
          return kind and fake.object({ TypeB = TYPES[kind] })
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
  fake.press("SHIFT+F9")
  return tile
end

-- Smart mode hides crafted one-time items alone and keeps the game's order.
healthy()
start()
fake.press("SHIFT+F9")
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
fake.press("SHIFT+F9")
call("OnHoveredRecipeSlot", menu, lingering)
fake.press("SHIFT+F9")
expect(menu, without("Bow", table.unpack(SMART)))

-- Nothing pointed at, or typing in the search box, is ignored.
local tile = tileFor(menu, "ClothArmor")
call("OnHoveredRecipeSlot", menu, tile)
call("OnUnhoveredRecipeSlot", menu, tile)
fake.press("SHIFT+F9")
call("OnHoveredRecipeSlot", menu, tile)
menu.typing = true
fake.press("SHIFT+F9")
fake.press("SHIFT+F10")
menu.typing = false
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
fake.press("SHIFT+F9")
assert(fake.queued == 1 and fake.logged("failed") == 0)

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
  assert(fake.logged("automatic hiding failed") == 1, name)
  pointAndPress(menu, "Bow")
  expect(menu, without("Bow"))
end

-- With smart off only manual choices hide.
healthy()
local config = fake.read(dir .. "/config.lua")
fake.write(dir .. "/config.lua", (config:gsub("smart = true", "smart = false")))
start()
fake.write(dir .. "/config.lua", config)
world = "manual"
menu = openBench()
expect(menu, without())
pointAndPress(menu, "Bow")
expect(menu, without("Bow"))

-- A list that can't be read is left whole.
healthy()
start()
menu = openBench()
menu.CommonTileView_146.GetItemAt = nil
menu:RefleshFIltering()
expect(menu, without())
