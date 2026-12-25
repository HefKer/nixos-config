local fake = require("fake")
local dir = ...

local BENCH =
  "/Game/Pal/Blueprint/UI/UserInterface/IngameMenu/WBP_IngameMenu_WorkSpace.WBP_IngameMenu_WorkSpace_C"
fake.objects["/Script/Engine.Default__GameplayStatics"] = fake.object({
  GetGameState = function() return { GetWorldSaveDirectoryName = function() return "ABCD" end } end,
})

local call
local function start()
  fake.load(dir)
  call = fake.class(BENCH, { Setup = function() end, Destruct = function() end })
end

start()
fake.press("SHIFT+F12")
assert(fake.queued == 0, "a key press queued work with no bench open")

local menu = fake.object()
call("Setup", menu)
fake.press("SHIFT+F12")
fake.press("SHIFT+F12")
assert(fake.logged("marked 2 times") == 1)

-- The count outlives a restart, and a closed or destroyed bench is left alone.
start()
call("Setup", menu)
fake.press("SHIFT+F12")
assert(fake.logged("marked 3 times") == 1)
call("Destruct", menu)
fake.press("SHIFT+F12")
call("Setup", menu)
menu.destroy()
fake.press("SHIFT+F12")
assert(fake.logged("marked") == 1 and fake.logged("failed") == 0)
