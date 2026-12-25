local kit = require("kit")
local store = require("store")
local rules = require("rules")

kit.name("RecipeHider")

local config = kit.config({
  smart = true,
  hideKey = "SHIFT+F9",
  showKey = "SHIFT+F10",
  oneTime = {
    "Essential_AdditionalInventory",
    "Essential_PalGear",
    "Essential_Lamp",
    "Essential_UnlockPlayerFuture",
  },
})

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
-- Item data is fixed while the game runs.
local oneTimeById = {}
local oneTimeTypes

local function readOneTimeTypes()
  local values, types = kit.enum("/Script/Pal.EPalItemTypeB"), {}
  for _, name in ipairs(config.oneTime) do
    if values[name] then
      types[values[name]] = true
    else
      kit.log("this game build has no item kind %s", tostring(name))
    end
  end
  return types
end

-- A recipe and its item share one id for every one-time item; any other recipe id finds no such item.
local function isOneTime(id, items)
  if oneTimeById[id] == nil then
    local data = items:GetStaticItemData(FName(id))
    oneTimeById[id] = kit.valid(data) and oneTimeTypes[data.TypeB] == true
  end
  return oneTimeById[id]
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

-- id -> true for what the smart rule hides; any failure hides nothing.
local function smartHidden(menu, ids)
  if not config.smart then return {} end
  return kit.try("the automatic hiding", function()
    oneTimeTypes = oneTimeTypes or readOneTimeTypes()
    local items = StaticFindObject("/Script/Pal.Default__PalUtility"):GetItemIDManager(menu)
    if not kit.valid(items) then error("no item data") end
    local hidden, counts = {}, nil
    for _, id in ipairs(ids) do
      if isOneTime(id, items) then
        counts = counts or craftCounts(menu)
        hidden[id] = rules.hidden(nil, true, counts[id:lower()])
      end
    end
    return hidden
  end) or {}
end

local function isHidden(id)
  local choice = bench.choices[id]
  return rules.hidden(choice) or (choice == nil and bench.smart[id] == true)
end

local function open(menu)
  if bench and kit.same(bench.menu, menu) then return end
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

kit.hookClass(BENCH, {
  Setup = function(context) refresh(context:get()) end,
  RefleshFIltering = function(context) refresh(context:get()) end,
  Destruct = function(context)
    if bench and kit.same(bench.menu, context:get()) then bench = nil end
  end,
  OnHoveredRecipeSlot = function(_, slot)
    if bench then bench.tile = slot:get() end
  end,
  OnUnhoveredRecipeSlot = function(_, slot)
    if bench and kit.same(bench.tile, slot:get()) then bench.tile = nil end
  end,
  [TILE_SHOWN] = function(_, item, widget)
    if not bench or not (bench.showing or next(tinted)) then return end
    paint(widget:get(), item:get().RecipeID:ToString())
  end,
})

local function usable()
  if not bench then return false end
  if not kit.valid(bench.menu) then
    bench = nil
    return false
  end
  return not bench.menu.PalEditableTextBox_Search:HasKeyboardFocus()
end

local function isOpen() return bench ~= nil end

kit.bind(config.hideKey, "SHIFT+F9", isOpen, function()
  if not usable() or not kit.valid(bench.tile) then return end
  local tile = bench.tile
  local id = tile.RecipeID:ToString()
  local hidden = isHidden(id)
  -- A tile whose recipe just left the list can linger under a still mouse.
  if id == "None" or (hidden and not bench.showing) then return end
  bench.choices[id] = rules.toggled(hidden)
  if bench.path then kit.try("saving the hidden recipes", store.save, bench.path, bench.choices) end
  if bench.showing then paint(tile, id) else refresh(bench.menu) end
end)

kit.bind(config.showKey, "SHIFT+F10", isOpen, function()
  if not usable() then return end
  bench.showing = not bench.showing
  bench.menu:RefleshFIltering()
end)

kit.log("loaded, %s hides a recipe, %s shows the hidden ones", config.hideKey, config.showKey)
