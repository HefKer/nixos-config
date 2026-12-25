-- Plumbing every mod here shares; the build copies it beside the mod's main.lua.
local kit = {}

local modName = "OwnMod"
local logged = {}

function kit.name(name)
  modName = name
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

function kit.valid(object)
  if object == nil then return false end
  local ok, valid = pcall(function() return object:IsValid() end)
  return ok and valid == true
end

function kit.same(a, b)
  return kit.valid(a) and kit.valid(b) and a:GetAddress() == b:GetAddress()
end

-- fn's result, or nil with the first failure of `what` logged.
function kit.try(what, fn, ...)
  local result = table.pack(pcall(fn, ...))
  if result[1] then return table.unpack(result, 2, result.n) end
  kit.logOnce(what, "%s failed, so it is skipped: %s", what, tostring(result[2]))
end

function kit.guard(what, fn)
  return function(...) return kit.try(what, fn, ...) end
end

local function modDir()
  return debug.getinfo(1, "S").source:gsub("^@", ""):gsub("[^/\\]*$", "") .. "../"
end

-- config.lua beside Scripts/ over `defaults`; a missing, broken or wrongly typed value keeps its default.
function kit.config(defaults)
  local config = {}
  for key, value in pairs(defaults) do config[key] = value end
  local chunk, problem = loadfile(modDir() .. "config.lua", "t", {})
  local ok, read = false, problem
  if chunk then ok, read = pcall(chunk) end
  if not ok or type(read) ~= "table" then
    kit.log("config.lua can't be read, using the defaults: %s", tostring(read))
    return config
  end
  for key, value in pairs(read) do
    if defaults[key] ~= nil and type(value) == type(defaults[key]) then
      config[key] = value
    else
      kit.log("config.lua: %s is unknown or has the wrong type, ignored", tostring(key))
    end
  end
  return config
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
function kit.bind(combo, default, ready, fn)
  local key, modifiers = parseCombo(combo)
  if not key then
    kit.log("unknown key %s, using %s", combo, default)
    key, modifiers = parseCombo(default)
  end
  local function pressed()
    if ready() then ExecuteInGameThread(kit.guard("key " .. combo, fn)) end
  end
  if #modifiers > 0 then
    RegisterKeyBind(key, modifiers, pressed)
  else
    RegisterKeyBind(key, pressed)
  end
end

-- Hooks blueprint functions, which run after the original, as soon as their class is loaded.
function kit.hookClass(class, hooks)
  local installed = {}
  local function install()
    local all = true
    for name, fn in pairs(hooks) do
      if not installed[name] then
        local path = class .. ":" .. name
        if kit.valid(StaticFindObject(path)) and pcall(RegisterHook, path, kit.guard(name, fn)) then
          installed[name] = true
        else
          all = false
        end
      end
    end
    return all
  end
  if install() then return end
  NotifyOnNewObject(class, function()
    local all = install()
    if not all then kit.logOnce(class, "this game build lacks a function the mod hooks in %s", class) end
    return all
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
