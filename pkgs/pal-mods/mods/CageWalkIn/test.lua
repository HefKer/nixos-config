local fake = require("fake")
local dir = ...

local PART = "/Script/Pal.PalMapObjectDisplayCharacterParameterComponent"
local MOVED = "/Script/Pal.PalMapObjectDisplayCharacterModel:OnUpdateCharacterContainer_ServerInternal"
local BUILT = "/Script/Pal.PalBuildObject:OnFinishBuildWork_ServerInternal"
local PAWN, PLAYER, CLIMB, BLOCK = 2, 16, 27, 2

local CAGE = "BP_BuildObject_DisplayCharacter_C"
local settle = fake.settle

local function part()
  local responses = { [PAWN] = BLOCK, [PLAYER] = BLOCK, [CLIMB] = BLOCK }
  return fake.object({
    responses = responses,
    SetCollisionResponseToChannel = function(_, channel, response) responses[channel] = response end,
  })
end

local function cage()
  local parts = { CageFloorCollision = part(), CageCollisionCeiling = part() }
  for side = 1, 4 do
    parts["CageWallCollision" .. side] = part()
    parts["CageWall" .. side] = part()
  end
  return fake.object(parts)
end

local function start(...)
  fake.instances[CAGE] = { ... }
  fake.objects[PART], fake.objects[MOVED], fake.objects[BUILT] = fake.object(), fake.object(), fake.object()
  fake.load(dir)
end

local function announce() for _, fn in ipairs(fake.waiting[PART]) do assert(not fn()) end end
local function hook(path, context) for _, fn in ipairs(fake.hooks[path]) do fn(fake.param(context)) end end
local function building(id) return fake.object({ BuildObjectId = fake.name(id) }) end

local function assertWalls(object, response)
  for side = 1, 4 do
    for _, name in ipairs({ "CageWallCollision" .. side, "CageWall" .. side }) do
      local got = object[name].responses
      assert(got[PLAYER] == response and got[CLIMB] == response, name .. " is wrong for the player")
      assert(got[PAWN] == BLOCK, name .. " lets Pals out")
    end
  end
  for _, name in ipairs({ "CageFloorCollision", "CageCollisionCeiling" }) do
    assert(object[name].responses[PLAYER] == BLOCK, name .. " no longer holds the player")
  end
end

-- Nothing is queued without a cage; every cage opens once announced, and only after a delay.
local first, second = cage(), cage()
start(first, second)
assert(#fake.delayed == 0)
announce()
assertWalls(first, BLOCK)
assert(settle() == 2)
assertWalls(first, 0)
assertWalls(second, 0)

-- Someone moved in, or the build finished: walls the game reset are opened again.
for _, event in ipairs({ { MOVED }, { BUILT, building("DisplayCharacter") } }) do
  local reset = cage()
  start(reset)
  hook(event[1], event[2])
  settle()
  assertWalls(reset, 0)
end
start(cage())
hook(BUILT, building("Wooden_Wall"))
assert(#fake.delayed == 0, "another building queued work")

-- Cages gone by the time the work runs, or none at all.
local gone = cage()
gone.destroy()
start(gone)
announce()
settle()
assertWalls(gone, BLOCK)
fake.instances[CAGE] = nil
announce()
settle()
assert(fake.logged("is off") == 0)

-- A build lacking one wall still opens the others, and says so once, on screen too.
fake.title()
local odd = cage()
odd.CageWall1 = nil
start(odd, cage())
fake.enterWorld()
announce()
fake.delayed[2] = nil
settle()
assert(fake.logged("is off") == 0, "judged a cage that may still be loading")
announce()
settle()
settle()
assert(#fake.banners == 1 and fake.banners[1] == "Cage Walk-In: walking through some cage walls is off, the game changed")
assert(odd.CageWallCollision4.responses[PLAYER] == 0 and fake.logged("no CageWall1") == 1)

-- A build lacking the hooked functions still opens cages as they load.
fake.title()
fake.instances[CAGE] = { first }
fake.objects[MOVED], fake.objects[BUILT] = nil, nil
fake.load(dir)
first.CageWall1.responses[PLAYER] = BLOCK
announce()
settle()
assertWalls(first, 0)

-- Those failed while the title was showing, so the player reads it once in the world.
assert(#fake.banners == 0)
fake.enterWorld()
settle()
assert(#fake.banners == 2 and fake.banners[2] == "Cage Walk-In: opening a cage you just built is off, the game changed")

-- Without what announces a cage, the mod says so instead of failing to load.
start()
fake.objects[PART] = nil
fake.load(dir)
assert(fake.logged("walking through cage walls is off") == 1 and fake.logged("loaded") == 1)

-- With no wall opening, all of it is off.
local shut = cage()
for side = 1, 4 do shut["CageWallCollision" .. side], shut["CageWall" .. side] = nil, nil end
start(shut)
announce()
settle()
assert(fake.logged("walking through cage walls is off") == 1)
