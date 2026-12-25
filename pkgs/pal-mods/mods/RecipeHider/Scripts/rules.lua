-- What to hide, with no game calls, so test.lua covers all of it.
local rules = {}

rules.HIDE, rules.SHOW = "hide", "show"

-- A manual choice wins both ways; without one, only a crafted one-time item hides.
function rules.hidden(choice, oneTime, crafted)
  if choice == rules.HIDE then return true end
  if choice == rules.SHOW then return false end
  return oneTime == true and (crafted or 0) > 0
end

function rules.toggled(hidden)
  return hidden and rules.SHOW or rules.HIDE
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
