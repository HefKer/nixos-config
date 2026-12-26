-- Players walk through viewing cage walls; Pals and captured people, on another collision channel, stay in.
local kit = require("kit")

kit.name("CageWalkIn", "Cage Walk-In")

-- What can turn off on its own, as the player reads it.
local WALK_IN = "walking through cage walls"
local SOME_WALLS = "walking through some cage walls"
local AFTER_MOVE = "opening a cage again when someone moves in"
local AFTER_BUILD = "opening a cage you just built"

local ANNOUNCED = "/Script/Pal.PalMapObjectDisplayCharacterParameterComponent"
local CAGE = "BP_BuildObject_DisplayCharacter_C"

-- The two channels a wall lets through, numbered by the game's DefaultEngine.ini.
local PLAYER_PAWN = 16 -- ECC_GameTraceChannel3, the player's own body
local CLIMB_RAY = 27 -- ECC_GameTraceChannel14, or walking into a wall would start a climb
local IGNORE = 0

local function openWall(cage, name)
  local wall = cage[name]
  if not kit.valid(wall) then error("no " .. name .. " in this game build") end
  wall:SetCollisionResponseToChannel(PLAYER_PAWN, IGNORE)
  wall:SetCollisionResponseToChannel(CLIMB_RAY, IGNORE)
end

-- Cages with a wall that didn't open: it may still be loading, so only a second failure counts.
local failedOnce = {}

local function openCages()
  local opened = 0
  for _, cage in ipairs(FindAllOf(CAGE) or {}) do
    if kit.valid(cage) then
      -- Each side is an invisible box and a see-through mesh, and both block.
      local failed = 0
      for side = 1, 4 do
        for _, name in ipairs({ "CageWallCollision" .. side, "CageWall" .. side }) do
          if not kit.attempt("opening " .. name, openWall, cage, name) then failed = failed + 1 end
        end
      end
      local address = cage:GetAddress()
      -- With only some lost the others still open, so SOME_WALLS just names the loss.
      if failed > 0 and failedOnce[address] then
        kit.off(failed == 8 and WALK_IN or SOME_WALLS, "%d of 8 pieces of a cage's walls can't be opened", failed)
      end
      failedOnce[address] = failed > 0 or nil
      opened = opened + 1
    end
  end
  if opened > 0 then kit.logOnce("opened", "opened the walls of %d cage(s)", opened) end
end

-- A cage's parts don't exist yet when it is announced, and the game may still set its collision
-- up after the first pass, so there is a second. Cages are looked up again rather than held on to.
local function openSoon()
  for _, delay in ipairs({ 1000, 5000 }) do
    ExecuteInGameThreadWithDelay(delay, kit.guard(WALK_IN, openCages))
  end
end

-- Only cages have this part, so it announces each one built or loaded.
kit.try(WALK_IN, function()
  if not kit.valid(StaticFindObject(ANNOUNCED)) then error("no " .. ANNOUNCED) end
  NotifyOnNewObject(ANNOUNCED, function() openSoon() end)
end)

-- Finishing a building restores its collision, and so may moving someone in.
kit.try(AFTER_MOVE, RegisterHook,
  "/Script/Pal.PalMapObjectDisplayCharacterModel:OnUpdateCharacterContainer_ServerInternal",
  function() openSoon() end)
kit.try(AFTER_BUILD, RegisterHook, "/Script/Pal.PalBuildObject:OnFinishBuildWork_ServerInternal",
  kit.guard(AFTER_BUILD, function(context)
    if context:get().BuildObjectId:ToString() == "DisplayCharacter" then openSoon() end
  end))

kit.log("loaded")
