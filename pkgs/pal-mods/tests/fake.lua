-- A stand-in for UE4SS, enough to run a mod's real main.lua and press its keys.
local fake = { logs = {}, objects = {}, binds = {}, hooks = {}, waiting = {}, queued = 0 }

local address = 0

-- A live object; calls on it go to `fields`, so a test writes the methods its mod uses.
function fake.object(fields)
  address = address + 1
  local own, alive = address, true
  local object = fields or {}
  object.IsValid = object.IsValid or function() return alive end
  object.GetAddress = function() return own end
  object.destroy = function() alive = false end
  return object
end

function fake.name(text) return { ToString = function() return text end } end

function fake.param(value) return { get = function() return value end } end

function fake.array(values)
  return {
    ForEach = function(_, fn)
      for index, value in ipairs(values) do fn(index, fake.param(value)) end
    end,
  }
end

function fake.enum(prefix, values)
  return fake.object({
    ForEachName = function(_, fn)
      for name, value in pairs(values) do fn(fake.name(prefix .. "::" .. name), value) end
    end,
  })
end

-- Declares a loaded blueprint class: its functions become hookable, and `call` runs one with its hooks after it.
function fake.class(path, functions)
  for name in pairs(functions) do fake.objects[path .. ":" .. name] = fake.object() end
  for _, waiting in ipairs(fake.waiting[path] or {}) do waiting() end
  return function(name, context, ...)
    functions[name](context, ...)
    local params = {}
    for index, value in ipairs({ ... }) do params[index] = fake.param(value) end
    for _, hook in ipairs(fake.hooks[path .. ":" .. name] or {}) do
      hook(fake.param(context), table.unpack(params))
    end
  end
end

function fake.press(combo)
  assert(fake.binds[combo], "nothing is bound to " .. combo)()
end

function fake.logged(text)
  local count = 0
  for _, line in ipairs(fake.logs) do
    if line:find(text, 1, true) then count = count + 1 end
  end
  return count
end

-- Runs main.lua from the start, as a new game session does; files in LOCALAPPDATA stay.
function fake.load(dir)
  fake.logs, fake.binds, fake.hooks, fake.waiting, fake.queued = {}, {}, {}, {}, 0
  for _, name in ipairs(fake.modules(dir)) do package.loaded[name] = nil end
  dofile(dir .. "/Scripts/main.lua")
end

function fake.modules(dir)
  local names = {}
  for path in io.popen('ls "' .. dir .. '/Scripts"'):lines() do names[#names + 1] = path:gsub("%.lua$", "") end
  return names
end

function fake.read(path)
  local file = io.open(path, "rb")
  if not file then return end
  local text = file:read("a")
  file:close()
  return text
end

function fake.write(path, text)
  local file = assert(io.open(path, "wb"))
  file:write(text)
  file:close()
end

local names = setmetatable({}, { __index = function(_, key) return key:match("^[%u%d_]+$") and key or nil end })
Key, ModifierKey = names, { SHIFT = "SHIFT", CONTROL = "CONTROL", ALT = "ALT" }
FName = fake.name
print = function(text) fake.logs[#fake.logs + 1] = text end
StaticFindObject = function(path) return fake.objects[path] or fake.object({ IsValid = function() return false end }) end
RegisterHook = function(path, fn)
  assert(fake.objects[path], "hooked a function that isn't loaded: " .. path)
  fake.hooks[path] = fake.hooks[path] or {}
  table.insert(fake.hooks[path], fn)
end
NotifyOnNewObject = function(path, fn)
  fake.waiting[path] = fake.waiting[path] or {}
  table.insert(fake.waiting[path], fn)
end
RegisterKeyBind = function(key, modifiers, fn)
  if not fn then modifiers, fn = {}, modifiers end
  fake.binds[table.concat(modifiers, "+") .. (#modifiers > 0 and "+" or "") .. key] = fn
end
ExecuteInGameThread = function(fn)
  fake.queued = fake.queued + 1
  fn()
end

return fake
