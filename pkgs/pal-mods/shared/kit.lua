-- Plumbing every mod here shares; the build copies it beside the mod's main.lua.
local kit = {}

local modName, title = "OwnMod", "OwnMod"
local logged = {}

-- `shown` is the name in on-screen messages.
function kit.name(name, shown)
  modName, title = name, shown or name
end

function kit.log(format, ...)
  local text = select("#", ...) > 0 and string.format(format, ...) or format
  print("[" .. modName .. "] " .. text .. "\n")
end

function kit.logOnce(key, format, ...)
  if logged[key] then return end
  logged[key] = true
  kit.log(format, ...)
end

-- Whether fn ran; a failure is logged once and nothing turns off, for what isn't the game's doing.
function kit.attempt(what, fn, ...)
  local ok, problem = pcall(fn, ...)
  if not ok then kit.logOnce(what, "%s failed: %s", what, tostring(problem)) end
  return ok
end

function kit.valid(object)
  if object == nil then return false end
  local ok, valid = pcall(function() return object:IsValid() end)
  return ok and valid == true
end

function kit.same(a, b)
  return kit.valid(a) and kit.valid(b) and a:GetAddress() == b:GetAddress()
end

local NOTICE = "the on-screen notice"
local HUD_LOG = "/Script/Pal.PalLogWidget"
local IMPORTANT = 2 -- EPalLogPriority: a banner for 10 seconds, one after the other
local LOOK_EVERY, LOOKS = 5000, 24
local off = {}
local notices, looksLeft, waiting, listening = {}, 0, false, false

-- The game's message log, once the player stands in a world. A blueprint's own template of the widget has no pawn.
local function messageLog()
  for _, widget in ipairs(FindAllOf("PalLogWidget") or {}) do
    if kit.valid(widget) and kit.valid(widget:GetOwningPlayerPawn()) then
      local manager = StaticFindObject("/Script/Pal.Default__PalUtility"):GetLogManager(widget)
      if kit.valid(manager) then return manager end
    end
  end
end

local function draw(manager)
  if not kit.valid(StaticFindObject("/Script/Pal.PalLogManager:AddLog")) then error("no AddLog") end
  while notices[1] do
    manager:AddLog(IMPORTANT, FText(notices[1]), {})
    table.remove(notices, 1)
  end
end

-- Always from a delay, since the game ignores calls made inside its own hooks.
local function lookLater()
  if waiting then return end
  ExecuteInGameThreadWithDelay(LOOK_EVERY, function()
    waiting = false
    kit.attempt(NOTICE, function()
      if not notices[1] then return end
      looksLeft = looksLeft - 1
      local manager = messageLog()
      if manager then
        draw(manager)
      elseif looksLeft > 0 then
        lookLater()
      end
    end)
  end)
  waiting = true
end

local function startLooking()
  looksLeft = LOOKS
  lookLater()
end

-- With no HUD yet nothing is queued (UE4SS #1180); the HUD's own arrival starts the looking.
local function notify(text)
  notices[#notices + 1] = text
  if FindAllOf("PalLogWidget") then startLooking() end
  if listening then return end
  if not kit.valid(StaticFindObject(HUD_LOG)) then error("no " .. HUD_LOG) end
  NotifyOnNewObject(HUD_LOG, function()
    if notices[1] then kit.attempt(NOTICE, startLooking) end
  end)
  listening = true
end

function kit.isOff(part) return off[part] == true end

-- Turns a part off until the next launch: the reason in the log, and "<title>: <part> is off, the game changed" on screen.
function kit.off(part, format, ...)
  if off[part] then return end
  off[part] = true
  kit.log("%s is off: %s", part, select("#", ...) > 0 and string.format(format, ...) or format)
  kit.attempt(NOTICE, notify, string.format("%s: %s is off, the game changed", title, part))
end

-- fn's result; its first failure turns the part off, and a part that is off no longer runs.
function kit.try(part, fn, ...)
  if off[part] then return end
  local result = table.pack(pcall(fn, ...))
  if result[1] then return table.unpack(result, 2, result.n) end
  kit.off(part, "%s", tostring(result[2]))
end

function kit.guard(part, fn)
  return function(...) return kit.try(part, fn, ...) end
end

local function modDir()
  return debug.getinfo(1, "S").source:gsub("^@", ""):gsub("[^/\\]*$", "") .. "../"
end

local function readConfig()
  local file, problem = io.open(modDir() .. "config.lua", "rb")
  if not file then return nil, problem end
  local content, readProblem = file:read("a")
  file:close()
  return content, readProblem
end

-- A missing or cut-off file, or one that isn't a table, gives nil and the reason.
local function parseConfig(content)
  local chunk, problem = load(content:gsub("^\xEF\xBB\xBF", ""), "config.lua", "t", {})
  if not chunk then return nil, problem end
  local ok, values = pcall(chunk)
  if ok and type(values) == "table" then return values end
  return nil, ok and "it doesn't return a table" or tostring(values)
end

-- config.lua beside Scripts/ over `defaults`; a missing, broken or wrongly typed value keeps its default.
-- The second result reads the file again into the same table: call it when what the settings steer begins,
-- as a menu opening. True means the file changed and was taken; a broken file or wrong type keeps what was
-- set before. Settings named in `atLaunch` stay as they were at launch.
function kit.config(defaults, atLaunch)
  local config, fixed = {}, {}
  for key, value in pairs(defaults) do config[key] = value end
  local seen = false -- the last content, nil for an unreadable file

  local function reread()
    local content, problem = readConfig()
    if content == seen then return false end
    seen = content
    local values
    if content then values, problem = parseConfig(content) end
    if not values then
      problem = tostring(problem)
      kit.logOnce("config " .. problem, "config.lua can't be read, keeping the settings as they are: %s", problem)
      return false
    end
    for key in pairs(values) do
      if defaults[key] == nil then
        kit.logOnce("config " .. tostring(key), "config.lua: %s is unknown, ignored", tostring(key))
      end
    end
    for key, default in pairs(defaults) do
      local value = values[key]
      if value == nil then value = default end
      if type(value) ~= type(default) then
        kit.logOnce("config " .. key, "config.lua: %s has the wrong type, ignored", key)
      elseif not fixed[key] then
        config[key] = value
      end
    end
    return true
  end

  reread()
  for _, key in ipairs(atLaunch or {}) do fixed[key] = true end
  return config, reread
end

local function parseCombo(combo)
  local parts = {}
  for part in combo:upper():gmatch("[^+%s]+") do parts[#parts + 1] = part end
  local key = Key[table.remove(parts) or ""]
  local modifiers = {}
  for _, part in ipairs(parts) do
    if not ModifierKey[part] then return end
    modifiers[#modifiers + 1] = ModifierKey[part]
  end
  return key, modifiers
end

-- `ready` runs off the game thread, so it may only read Lua state; while it is false nothing is queued (UE4SS #1180).
function kit.bind(part, combo, default, ready, fn)
  local key, modifiers = parseCombo(combo)
  if not key then
    kit.log("unknown key %s, using %s", combo, default)
    key, modifiers = parseCombo(default)
  end
  local function pressed()
    if not off[part] and ready() then ExecuteInGameThread(kit.guard(part, fn)) end
  end
  if #modifiers > 0 then
    RegisterKeyBind(key, modifiers, pressed)
  else
    RegisterKeyBind(key, pressed)
  end
end

-- Hooks the blueprint functions a part needs, which run after the original, as soon as their class is loaded.
function kit.hookClass(part, class, hooks)
  local installed = {}
  local function install()
    local missing
    for name, fn in pairs(hooks) do
      if not installed[name] then
        local path = class .. ":" .. name
        if kit.valid(StaticFindObject(path)) and pcall(RegisterHook, path, kit.guard(part, fn)) then
          installed[name] = true
        else
          missing = name
        end
      end
    end
    return missing
  end
  if not install() then return end
  NotifyOnNewObject(class, function()
    if not install() then return true end
    -- The first object can come while the class is still loading, so only a second look counts.
    ExecuteInGameThreadWithDelay(1000, function()
      local missing = install()
      if missing then kit.off(part, "no %s to hook in %s", missing, class) end
    end)
    return true
  end)
end

-- A native enum as name -> number, so a patch that renumbers it can't change a meaning.
function kit.enum(path)
  local enum = StaticFindObject(path)
  if not kit.valid(enum) then error("no enum " .. path) end
  local values = {}
  enum:ForEachName(function(name, value)
    local text = name:ToString()
    values[text:match("::(.+)$") or text] = value
  end)
  return values
end

local function text(value)
  return type(value) == "string" and value or value:ToString()
end

-- The world's save folder name, or "unknown" where a joined server doesn't tell.
function kit.worldId(context)
  local ok, id = pcall(function()
    local statics = StaticFindObject("/Script/Engine.Default__GameplayStatics")
    local name = text(statics:GetGameState(context):GetWorldSaveDirectoryName())
    if name ~= "" then return name end
    return text(statics:GetGameInstance(context):GetSelectedWorldSaveDirectoryName())
  end)
  return ok and type(id) == "string" and id:match("^%w+$") or "unknown"
end

-- In the prefix, never in the save; the mod list's `config` glob OwnMod-* backs it up.
function kit.statePath(world)
  local base = os.getenv("LOCALAPPDATA")
  return base and string.format("%s/Pal/Saved/OwnMod-%s-%s.txt", base, modName, world)
end

return kit
