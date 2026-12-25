-- kit.lua and store.lua, as every mod gets them.
local fake = require("fake")
local kit, store = require("kit"), require("store")
local path = os.getenv("LOCALAPPDATA") .. "/shared-test.txt"

local function same(a, b)
  for key, value in pairs(a) do assert(b[key] == value, key) end
  for key in pairs(b) do assert(a[key] ~= nil, key) end
end

same(store.load(path), {})
store.save(path, { a = "1", ["b c"] = "" })
same(store.load(path), { a = "1", ["b c"] = "" })
store.save(path, { a = "2" })
same(store.load(path), { a = "2" })

local whole = fake.read(path)
for _, bad in ipairs({ "", "junk", whole:sub(1, -4), whole .. "a\t1\n", whole:gsub("a\t2", "a 2"), "\0\0\0", (whole:gsub("a\t2\n", "")) }) do
  fake.write(path, bad)
  local values, warning = store.load(path)
  same(values, { a = "1", ["b c"] = "" })
  assert(warning and fake.read(path .. ".bad") == bad)
end
fake.write(path .. ".bak", "junk too")
local values, warning = store.load(path)
same(values, {})
assert(warning)
store.save(path, { c = "3" })
same(store.load(path), { c = "3" })
assert(not pcall(store.save, path, { c = "line\nbreak" }))
same(store.load(path), { c = "3" })
same(store.decode(whole:gsub("\n", "\r\n")), { a = "2" })

local config = kit.config({ made = "up" })
assert(config.made == "up")

kit.bind("NOPE+F9", "SHIFT+F1", function() return true end, function() error("boom") end)
fake.press("SHIFT+F1")
fake.press("SHIFT+F1")
assert(fake.logged("unknown key NOPE+F9") == 1 and fake.logged("boom") == 1)
assert(kit.worldId(nil) == "unknown")
