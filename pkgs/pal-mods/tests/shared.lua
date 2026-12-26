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

local kitDir = package.searchpath("kit", package.path):gsub("[^/]*$", "")
local settings = kitDir .. "../config.lua"
local original = fake.read(settings)

-- No config.lua: the defaults, said once, however often it is read.
os.remove(settings)
local config, reread = kit.config({ made = "up" })
assert(config.made == "up" and not reread() and not reread() and config.made == "up")
assert(fake.logged("config.lua can't be read") == 1)

-- Read again into the same table: only a changed, whole file counts.
fake.logs = {}
fake.write(settings, "\xEF\xBB\xBFreturn { on = false, key = 'F1', list = { 'a' } }")
config, reread = kit.config({ on = true, key = "F2", size = 1, list = {} }, { "key" })
assert(config.on == false and config.key == "F1" and config.size == 1 and config.list[1] == "a")
config.size = 5
assert(not reread() and config.size == 5, "an unchanged file was applied again")
fake.write(settings, "return { on = true, key = 'F3', size = 2 }")
assert(reread() and config.on == true and config.size == 2 and #config.list == 0)
assert(config.key == "F1", "a setting read at launch changed")
for _, broken in ipairs({ "", "return { on = false, si", "return 7", "error('boom')" }) do
  fake.write(settings, broken)
  assert(not reread() and not reread() and config.on == true and config.size == 2, broken)
end
assert(fake.logged("config.lua can't be read") == 3, "each reason is said once")
os.remove(settings)
assert(not reread() and config.size == 2)
fake.write(settings, "return { on = false, size = 'big', extra = 1 }")
assert(reread() and config.on == false and config.size == 2, "a wrong type replaced a good value")
assert(fake.logged("size has the wrong type") == 1 and fake.logged("extra is unknown") == 1)
if original then fake.write(settings, original) else os.remove(settings) end

kit.bind("pressing", "NOPE+F9", "SHIFT+F1", function() return true end, function() error("boom") end)
fake.press("SHIFT+F1")
fake.press("SHIFT+F1")
assert(fake.logged("unknown key NOPE+F9") == 1 and fake.logged("boom") == 1)
assert(kit.worldId(nil) == "unknown")

-- On-screen notices, each case with a kit of its own, as each launch has.
local function launch()
  fake.logs, fake.waiting, fake.delayed = {}, {}, {}
  fake.title()
  package.loaded.kit = nil
  local fresh = require("kit")
  fresh.name("MyMod", "My Mod")
  return fresh
end
local function boom() error("boom") end
local SAID = "My Mod: jumping is off, the game changed"

-- Shown once, never from inside the failing call, and the part no longer runs; other parts do.
kit = launch()
fake.enterWorld()
kit.try("jumping", boom)
assert(#fake.banners == 0)
fake.settle()
assert(#fake.banners == 1 and fake.banners[1] == SAID)
local runs = 0
kit.try("jumping", function() runs = runs + 1 end)
kit.guard("jumping", boom)()
kit.off("jumping", "again")
assert(kit.try("running", function() return 7 end) == 7)
fake.enterWorld()
assert(fake.settle() == 0 and runs == 0 and #fake.banners == 1 and fake.logged("boom") == 1)
kit.off("running", "no %s", "legs")
fake.settle()
assert(#fake.banners == 2 and fake.logged("running is off: no legs") == 1)

-- Shown late: nothing is queued at the title, then the player's body is waited for.
kit = launch()
kit.try("jumping", boom)
assert(#fake.delayed == 0)
local template = fake.enterWorld()
template.pawn = nil
assert(fake.settle() == 1 and #fake.banners == 0)
template.pawn = fake.object()
assert(fake.settle() == 1 and #fake.banners == 1 and fake.settle() == 0)

-- A world left before that: the looking stops, and the next world shows it.
kit = launch()
kit.try("jumping", boom)
fake.enterWorld().pawn = nil
fake.instances.PalLogWidget = nil
local looks = 0
while fake.settle() > 0 do
  looks = looks + 1
  assert(looks < 100, "the looking never stops")
end
assert(#fake.banners == 0)
fake.enterWorld()
fake.settle()
assert(#fake.banners == 1)

-- The game lost what draws: one line in the log, and the mod goes on.
for _, lost in ipairs({
  "/Script/Pal.PalLogManager:AddLog", "/Script/Pal.Default__PalUtility", "/Script/Pal.PalLogWidget",
}) do
  kit = launch()
  fake.objects[lost] = nil
  fake.enterWorld()
  kit.try("jumping", boom)
  kit.try("running", boom)
  fake.settle()
  assert(#fake.banners == 0 or lost == "/Script/Pal.PalLogWidget", lost)
  assert(fake.logged("notice failed") == 1 and fake.logged("is off") == 2, lost)
end

-- A HUD arriving late in an older wait gets the full wait again.
kit = launch()
kit.try("jumping", boom)
fake.enterWorld().pawn = nil
for _ = 1, 23 do fake.settle() end
local late = fake.enterWorld()
late.pawn = nil
for _ = 1, 10 do fake.settle() end
late.pawn = fake.object()
fake.settle()
assert(#fake.banners == 1)

-- A message log that isn't up yet is waited for, and a notice that failed to draw is kept.
kit = launch()
local utility = fake.objects["/Script/Pal.Default__PalUtility"]
local ready = utility.GetLogManager
utility.GetLogManager = function() return nil end
fake.enterWorld()
kit.try("jumping", boom)
fake.settle()
utility.GetLogManager = function() return fake.object({ AddLog = boom }) end
fake.settle()
assert(#fake.banners == 0 and fake.logged("notice failed") == 1)
utility.GetLogManager = ready
fake.enterWorld()
fake.settle()
assert(#fake.banners == 1)
package.loaded.kit = nil
