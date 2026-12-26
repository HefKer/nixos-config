-- What to hide, with no game calls, so test.lua covers all of it.
local rules = {}

rules.HIDE, rules.SHOW = "hide", "show"

-- A manual choice wins both ways; without one, the smart rules decide.
function rules.hidden(choice, smart)
  if choice == rules.HIDE then return true end
  if choice == rules.SHOW then return false end
  return smart == true
end

function rules.toggled(hidden)
  return hidden and rules.SHOW or rules.HIDE
end

-- The item ids a recipe id may stand for: the game writes a few as Head001_1 for Head001, or _05 for _5.
function rules.itemIds(id)
  return { id, (id:gsub("_1$", "")), (id:gsub("_0(%d)$", "_%1")) }
end

-- What the rarities of one weapon or armor share, or nil. They are named X, X_2 .. X_5, but so are
-- some unrelated items (Spear_2 is the Metal Spear), whose rarity then doesn't fit the number.
function rules.family(id, rarity)
  local base, number = id:match("^(.+_Default)([1-5])$")
  if not base then base, number = id:match("^(.+)_0?([1-5])$") end
  if rarity ~= (tonumber(number) or 1) - 1 then return nil end
  return base or id
end

-- id -> true for what goes without being told: crafted one-time items, every rarity of an item but
-- the highest listed, and upgrades up to the best one crafted. Each recipe is { id, oneTime, family,
-- rarity }; counts are by lowercase id. `upgrades` is hand-edited, so anything in it that isn't an id matches nothing.
function rules.smart(recipes, counts, upgrades)
  local hidden, best = {}, {}
  local function crafted(id) return (counts[tostring(id):lower()] or 0) > 0 end
  for _, recipe in ipairs(recipes) do
    if recipe.oneTime and crafted(recipe.id) then hidden[recipe.id] = true end
    if recipe.family then best[recipe.family] = math.max(best[recipe.family] or 0, recipe.rarity) end
  end
  for _, recipe in ipairs(recipes) do
    if recipe.family and recipe.rarity < best[recipe.family] then hidden[recipe.id] = true end
  end
  for _, line in ipairs(upgrades) do
    local reached = 0
    for step, id in ipairs(type(line) == "table" and line or {}) do
      if crafted(id) then reached = step end
    end
    for step = 1, reached do hidden[line[step]] = true end
  end
  return hidden
end

-- Only known choices survive a load, so a stray value can't hide anything.
function rules.choices(values)
  local choices = {}
  for id, choice in pairs(values) do
    if choice == rules.HIDE or choice == rules.SHOW then choices[id] = choice end
  end
  return choices
end

return rules
