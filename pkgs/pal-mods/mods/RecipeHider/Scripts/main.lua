local kit = require("kit")
local store = require("store")
local rules = require("rules")

kit.name("RecipeHider", "Recipe Hider")

-- What can turn off on its own, as the player reads it.
local HIDING = "hiding"
local AUTOMATIC = "automatic hiding"
local ONE_TIME = "hiding some one-time items"
local RARITIES = "hiding lower rarities"
local BY_HAND = "hiding by hand"
local SHOWING = "showing hidden recipes"
local TINT = "tinting hidden recipes"
local KEYS = "using the hide and show keys"

local config, rereadConfig = kit.config({
  smart = true,
  hideKey = "SHIFT+LEFT_MOUSE_BUTTON",
  showKey = "SHIFT+F10",
  oneTime = {
    "Essential_AdditionalInventory",
    "Essential_PalGear",
    "Essential_Lamp",
    "Essential_UnlockPlayerFuture",
  },
  highestRarity = true,
  upgrades = {},
}, { "hideKey", "showKey" })

local BENCH =
  "/Game/Pal/Blueprint/UI/UserInterface/IngameMenu/WBP_IngameMenu_WorkSpace.WBP_IngameMenu_WorkSpace_C"
local TILE_SHOWN = "BndEvt__WBP_IngameMenu_WorkSpace_CommonTileView_146_K2Node_ComponentBoundEvent_6_"
  .. "OnListEntryInitializedDynamic__DelegateSignature"
local PLAIN = { R = 1, G = 1, B = 1, A = 1 }
local TINTED = { R = 1, G = 0.35, B = 0.85, A = 0.55 }

-- The open bench, dropped when it closes: { menu, choices, path, showing, tile }.
local bench
-- Addresses of tinted tiles; it outlives the bench, since the game reuses tiles.
local tinted = {}
-- Fixed while neither the game nor config.lua changes: recipe id -> { id, oneTime, family, rarity }.
local recipeById = {}
local oneTimeTypes, rarityTypes

local function readOneTimeTypes()
  local values, types, missing = kit.enum("/Script/Pal.EPalItemTypeB"), {}, {}
  for _, name in ipairs(config.oneTime) do
    if values[name] then
      types[values[name]] = true
    else
      missing[#missing + 1] = tostring(name)
    end
  end
  if missing[1] then kit.off(ONE_TIME, "no item kind %s", table.concat(missing, ", ")) end
  return types
end

local function readRarityTypes()
  if not config.highestRarity then return {} end
  return kit.try(RARITIES, function()
    local values = kit.enum("/Script/Pal.EPalItemTypeA")
    if not (values.Weapon and values.Armor) then error("no item kind Weapon or Armor") end
    return { [values.Weapon] = true, [values.Armor] = true }
  end) or {}
end

local function describe(id, items)
  if recipeById[id] then return recipeById[id] end
  local recipe = { id = id }
  for _, itemId in ipairs(rules.itemIds(id)) do
    local data = items:GetStaticItemData(FName(itemId))
    if kit.valid(data) then
      recipe.oneTime = oneTimeTypes[data.TypeB] == true
      recipe.rarity = data.Rarity
      recipe.family = rarityTypes[data.TypeA] and rules.family(id, data.Rarity) or nil
      break
    end
  end
  recipeById[id] = recipe
  return recipe
end

local function craftCounts(menu)
  local counts = {}
  local record = menu:GetOwningPlayer().PlayerState:GetRecordData()
  record.CraftItemCount.Items:ForEach(function(_, element)
    local entry = element:get()
    counts[entry.Key:ToString():lower()] = entry.Value
  end)
  return counts
end

-- id -> true for what the smart rules hide; any failure hides nothing.
local function smartHidden(menu, ids)
  if not config.smart then return {} end
  return kit.try(AUTOMATIC, function()
    oneTimeTypes = oneTimeTypes or readOneTimeTypes()
    rarityTypes = rarityTypes or readRarityTypes()
    local items = StaticFindObject("/Script/Pal.Default__PalUtility"):GetItemIDManager(menu)
    if not kit.valid(items) then error("no item data") end
    local recipes = {}
    for _, id in ipairs(ids) do recipes[#recipes + 1] = describe(id, items) end
    return rules.smart(recipes, craftCounts(menu), config.upgrades)
  end) or {}
end

local function isHidden(id)
  return rules.hidden(bench.choices[id], bench.smart[id])
end

local function open(menu)
  if bench and kit.same(bench.menu, menu) then return end
  if rereadConfig() then recipeById, oneTimeTypes, rarityTypes = {}, nil, nil end
  bench = { menu = menu, choices = {}, smart = {} }
  bench.path = kit.statePath(kit.worldId(menu))
  if not bench.path then return end
  local values, warning = store.load(bench.path)
  if warning then kit.log("%s", warning) end
  bench.choices = rules.choices(values)
end

-- Takes the hidden recipes out of the list the game just filled.
local function refresh(menu)
  open(menu)
  bench.tile = nil
  local list = menu.CommonTileView_146
  local entries, ids = {}, {}
  for index = 0, list:GetNumItems() - 1 do
    local item = list:GetItemAt(index)
    local id = item.RecipeID:ToString()
    entries[#entries + 1] = { item = item, id = id }
    ids[#ids + 1] = id
  end
  bench.smart = smartHidden(menu, ids)
  if bench.showing then return end
  for _, entry in ipairs(entries) do
    if isHidden(entry.id) then list:RemoveItem(entry.item) end
  end
end

local function paint(tile, id)
  local address = tile:GetAddress()
  local wanted = bench.showing and isHidden(id) or nil
  if wanted == tinted[address] then return end
  tile:SetColorAndOpacity(wanted and TINTED or PLAIN)
  tinted[address] = wanted
end

kit.hookClass(HIDING, BENCH, {
  Setup = function(context) refresh(context:get()) end,
  RefleshFIltering = function(context) refresh(context:get()) end,
})

-- A part of its own: without it the keys would queue work with no bench open (UE4SS #1180).
kit.hookClass(KEYS, BENCH, {
  Destruct = function(context)
    if bench and kit.same(bench.menu, context:get()) then bench = nil end
  end,
})

kit.hookClass(BY_HAND, BENCH, {
  OnHoveredRecipeSlot = function(_, slot)
    if bench then bench.tile = slot:get() end
  end,
  OnUnhoveredRecipeSlot = function(_, slot)
    if bench and kit.same(bench.tile, slot:get()) then bench.tile = nil end
  end,
})

kit.hookClass(TINT, BENCH, {
  [TILE_SHOWN] = function(_, item, widget)
    if not bench or not (bench.showing or next(tinted)) then return end
    paint(widget:get(), item:get().RecipeID:ToString())
  end,
})

local function usable()
  if not bench then return false end
  if kit.valid(bench.menu) then return true end
  bench = nil
  return false
end

local function typing() return bench.menu.PalEditableTextBox_Search:HasKeyboardFocus() end

-- Clicking a recipe is never typing, even with the cursor still in the search box.
local hideByMouse = config.hideKey:upper():find("MOUSE", 1, true) ~= nil

local function isOpen() return bench ~= nil and not kit.isOff(KEYS) end

kit.bind(BY_HAND, config.hideKey, "SHIFT+LEFT_MOUSE_BUTTON", isOpen, function()
  if not usable() or not kit.valid(bench.tile) or (not hideByMouse and typing()) then return end
  local tile = bench.tile
  local id = tile.RecipeID:ToString()
  local hidden = isHidden(id)
  -- A tile whose recipe just left the list can linger under a still mouse.
  if id == "None" or (hidden and not bench.showing) then return end
  bench.choices[id] = rules.toggled(hidden)
  if bench.path then kit.attempt("saving the hidden recipes", store.save, bench.path, bench.choices) end
  if bench.showing then kit.try(TINT, paint, tile, id) else kit.try(HIDING, refresh, bench.menu) end
end)

kit.bind(SHOWING, config.showKey, "SHIFT+F10", isOpen, function()
  if not usable() or typing() then return end
  bench.showing = not bench.showing
  bench.menu:RefleshFIltering()
end)

kit.log("loaded, %s hides a recipe, %s shows the hidden ones", config.hideKey, config.showKey)
