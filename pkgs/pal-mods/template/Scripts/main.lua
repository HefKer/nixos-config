-- The parts most mods need, as a working example: replace the bench with what yours is about.
local kit = require("kit")
local store = require("store")

kit.name("NewMod", "New Mod")

-- What can turn off on its own, as the player reads it: "New Mod: counting benches is off, the game changed".
local COUNTING = "counting benches"

local config, rereadConfig = kit.config({ count = true })

local BENCH =
  "/Game/Pal/Blueprint/UI/UserInterface/IngameMenu/WBP_IngameMenu_WorkSpace.WBP_IngameMenu_WorkSpace_C"

-- Held only while the menu is open: { menu, path, values }.
local open

kit.hookClass(COUNTING, BENCH, {
  Setup = function(context)
    local menu = context:get()
    if open and kit.same(open.menu, menu) then return end
    open = { menu = menu }
    rereadConfig()
    if not config.count then return end
    local path = kit.statePath(kit.worldId(menu))
    local values, warning = {}, nil
    if path then values, warning = store.load(path) end
    if warning then kit.log("%s", warning) end
    open.path, open.values = path, values
    values.opened = tostring((tonumber(values.opened) or 0) + 1)
    if path then kit.attempt("saving the count", store.save, path, values) end
    kit.logOnce("opened", "benches opened %s times in this world", values.opened)
  end,
  Destruct = function(context)
    if open and kit.same(open.menu, context:get()) then open = nil end
  end,
})

kit.log("loaded, counting %s", config.count and "on" or "off")
