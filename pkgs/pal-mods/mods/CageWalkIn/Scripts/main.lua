-- Players walk through viewing cage walls; Pals and captured people, on another collision channel, stay in.
local kit = require("kit")

kit.name("CageWalkIn")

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

local function openCages()
  local opened = 0
  for _, cage in ipairs(FindAllOf(CAGE) or {}) do
    if kit.valid(cage) then
      -- Each side is an invisible box and a see-through mesh, and both block.
      for side = 1, 4 do
        kit.try("CageWallCollision" .. side, openWall, cage, "CageWallCollision" .. side)
        kit.try("CageWall" .. side, openWall, cage, "CageWall" .. side)
      end
      opened = opened + 1
    end
  end
  if opened > 0 then kit.logOnce("opened", "opened the walls of %d cage(s)", opened) end
end

-- A cage's parts don't exist yet when it is announced, and the game may still set its collision
-- up after the first pass, so there is a second. Cages are looked up again rather than held on to.
local function openSoon()
  for _, delay in ipairs({ 1000, 5000 }) do
    ExecuteInGameThreadWithDelay(delay, kit.guard("opening cages", openCages))
  end
end

-- Only cages have this part, so it announces each one built or loaded.
NotifyOnNewObject("/Script/Pal.PalMapObjectDisplayCharacterParameterComponent", function() openSoon() end)

-- Finishing a building restores its collision, and so may moving someone in.
local function openAfter(path)
  kit.try("hooking " .. path, RegisterHook, path, function() openSoon() end)
end
openAfter("/Script/Pal.PalMapObjectDisplayCharacterModel:OnUpdateCharacterContainer_ServerInternal")
kit.try("hooking finished builds", RegisterHook, "/Script/Pal.PalBuildObject:OnFinishBuildWork_ServerInternal",
  kit.guard("finished build", function(context)
    if context:get().BuildObjectId:ToString() == "DisplayCharacter" then openSoon() end
  end))

kit.log("loaded")
