-- The parts most mods need, as a working example: replace the bench with what yours is about.
local kit = require("kit")
local store = require("store")

kit.name("NewMod")

local config = kit.config({ key = "SHIFT+F12" })

local BENCH =
  "/Game/Pal/Blueprint/UI/UserInterface/IngameMenu/WBP_IngameMenu_WorkSpace.WBP_IngameMenu_WorkSpace_C"

-- Held only while the menu is open: { menu, path, values }.
local open

kit.hookClass(BENCH, {
  Setup = function(context)
    local menu = context:get()
    local path = kit.statePath(kit.worldId(menu))
    local values, warning = {}, nil
    if path then values, warning = store.load(path) end
    if warning then kit.log("%s", warning) end
    open = { menu = menu, path = path, values = values }
  end,
  Destruct = function(context)
    if open and kit.same(open.menu, context:get()) then open = nil end
  end,
})

kit.bind(config.key, "SHIFT+F12", function() return open ~= nil end, function()
  if not open or not kit.valid(open.menu) then
    open = nil
    return
  end
  open.values.marks = tostring((tonumber(open.values.marks) or 0) + 1)
  if open.path then store.save(open.path, open.values) end
  kit.log("marked %s times", open.values.marks)
end)

kit.log("loaded")
