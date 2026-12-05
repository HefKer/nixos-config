-- What the prompt pane sends for the text you wrote. Claude Code reads a leading `!` as
-- its bash-mode prefix, so a prompt that starts with a pasted image's `![](path)` embed
-- would run `[](path)` as a shell command; that embed goes as the bare path, which
-- Claude can Read. The buffer keeps the embed (snacks.image previews it), and a prompt
-- you start with `!cmd` goes unchanged.
-- A prompt ending in an `@path` mention gets a trailing space: the paste opens Claude's
-- file-suggestion menu, and when it shows before herdr's Enter, Enter picks a
-- suggestion instead of sending, leaving the prompt unsent.
local M = {}

---@param text string
---@return string
function M.wire(text)
  local path, rest = text:match("^!%[[^%]\n]*%]%(([^)\n]+)%)(.*)$")
  if path then
    text = path .. rest
  end
  if text:match("^@%S+$") or text:match("%s@%S+$") then
    text = text .. " "
  end
  return text
end

return M
