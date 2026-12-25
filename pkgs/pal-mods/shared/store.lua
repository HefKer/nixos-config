-- A flat string -> string table in a text file, with the previous version kept as .bak.
local store = {}

local HEADER = "own-mod-state 1"

function store.encode(values)
  local keys = {}
  for key, value in pairs(values) do
    assert(key:match("^[^\t\r\n]+$") and value:match("^[^\t\r\n]*$"), "state holds a tab or newline")
    keys[#keys + 1] = key
  end
  table.sort(keys)
  local lines = { HEADER }
  for _, key in ipairs(keys) do lines[#lines + 1] = key .. "\t" .. values[key] end
  lines[#lines + 1] = "end " .. #keys
  return table.concat(lines, "\n") .. "\n"
end

-- nil for anything but a whole file: the last line counts the entries, so a cut-off one is caught.
function store.decode(text)
  local values, count, first, closed = {}, 0, true, false
  for line in text:gsub("\r", ""):gmatch("[^\n]+") do
    if closed then return nil end
    if first then
      if line ~= HEADER then return nil end
      first = false
    elseif line:match("^end %d+$") then
      if tonumber(line:sub(5)) ~= count then return nil end
      closed = true
    else
      local key, value = line:match("^([^\t]+)\t([^\t]*)$")
      if not key or values[key] then return nil end
      values[key], count = value, count + 1
    end
  end
  return closed and values or nil
end

local function read(path)
  local file = io.open(path, "rb")
  if not file then return end
  local content = file:read("a")
  file:close()
  return content or ""
end

local function write(path, content)
  local file = assert(io.open(path, "wb"))
  local ok, problem = file:write(content)
  local closed = file:close()
  assert(ok and closed, problem or "write failed")
end

-- The values, and a warning when the file was damaged; a damaged file is kept as .bad.
function store.load(path)
  local content = read(path)
  local values = content and store.decode(content)
  if values then return values end
  if content then pcall(write, path .. ".bad", content) end
  local backup = read(path .. ".bak")
  values = backup and store.decode(backup)
  if values then return values, "state file missing or damaged, loaded its previous version" end
  if content or backup then return {}, "state file damaged, starting empty" end
  return {}
end

-- Windows can't rename over a file, so the old one moves aside first; load falls back to it if this stops halfway.
function store.save(path, values)
  local content = store.encode(values)
  write(path .. ".new", content)
  assert(read(path .. ".new") == content, "state file didn't read back")
  local current = read(path)
  if current and store.decode(current) then
    os.remove(path .. ".bak")
    assert(os.rename(path, path .. ".bak"))
  else
    os.remove(path)
  end
  assert(os.rename(path .. ".new", path))
end

return store
