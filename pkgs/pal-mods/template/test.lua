local fake = require("fake")
local dir = ...

local BENCH =
  "/Game/Pal/Blueprint/UI/UserInterface/IngameMenu/WBP_IngameMenu_WorkSpace.WBP_IngameMenu_WorkSpace_C"
local state = os.getenv("LOCALAPPDATA") .. "/Pal/Saved/OwnMod-NewMod-ABCD.txt"
fake.objects["/Script/Engine.Default__GameplayStatics"] = fake.object({
  GetGameState = function() return { GetWorldSaveDirectoryName = function() return "ABCD" end } end,
})

local call
local function start()
  fake.load(dir)
  call = fake.class(BENCH, { Setup = function() end, Destruct = function() end })
end

start()
assert(next(fake.binds) == nil, "the template binds a key")
local menu = fake.object()
call("Setup", menu)
call("Setup", menu)
call("Destruct", menu)
call("Setup", menu)
assert(fake.logged("opened 1 times") == 1 and fake.logged("benches opened") == 1)

-- The count outlives a restart, and a destroyed bench doesn't block the next one.
start()
call("Setup", menu)
assert(fake.logged("opened 3 times") == 1)
menu.destroy()
call("Setup", fake.object())
start()
call("Setup", fake.object())
assert(fake.logged("opened 5 times") == 1 and fake.logged("is off") == 0)

-- A game that answers nothing counts under `unknown` and breaks nothing.
fake.objects["/Script/Engine.Default__GameplayStatics"] = nil
start()
call("Setup", fake.object())
assert(fake.logged("opened 1 times") == 1 and fake.logged("is off") == 0)

-- Switched off, it counts nothing; switched back on while playing, it counts from the next bench.
local before, settings = fake.read(state), fake.read(dir .. "/config.lua")
fake.write(dir .. "/config.lua", "return { count = false }")
start()
call("Setup", fake.object())
assert(fake.logged("counting off") == 1 and fake.logged("benches opened") == 0 and fake.read(state) == before)
fake.write(dir .. "/config.lua", settings)
call("Setup", fake.object())
assert(fake.logged("opened 2 times") == 1)
