-- Options are automatically loaded before lazy.nvim startup
-- Default options that are always set: https://github.com/LazyVim/LazyVim/blob/main/lua/lazyvim/config/options.lua
-- Add any additional options here

-- Soft-wrap long lines at word boundaries in every buffer. LazyVim turns wrap off
-- and back on only for text filetypes (its wrap_spell autocmd); <leader>uw still toggles.
vim.opt.wrap = true
vim.opt.linebreak = true

-- Heavy lines for split borders, so a split reads as a border and not a faint rule.
vim.opt.fillchars:append({
  horiz = "━",
  horizup = "┻",
  horizdown = "┳",
  vert = "┃",
  vertleft = "┫",
  vertright = "┣",
  verthoriz = "╋",
})

-- Rounded border on LSP hover, signature help and diagnostic floats. Their
-- background is cleared for WezTerm's opacity (plugins/colorscheme.lua), so
-- without one a float reads as more lines of code.
vim.o.winborder = "rounded" -- none|single|double|rounded|solid|shadow|bold

-- Trailing spaces and non-breaking spaces as glyphs no code uses: the default
-- "-" and "+" read as operators ("return 1--"). tab is nvim's default.
vim.opt.listchars = { tab = "> ", trail = "·", nbsp = "␣" } -- trail: -|·|•  nbsp: +|␣|⍽

-- nvim's wl-clipboard provider waits on wl-paste with no timeout, so an app
-- that owns the selection but never sends its data froze every nvim that read
-- the + or * register. A paste gives up after a second instead.
-- Inside herdr or over SSH a yank goes out as OSC 52 instead, which herdr
-- forwards to whichever terminal is attached: wl-copy would fill this host's
-- clipboard, not that of the machine typing. Pastes still read this host's.
-- Pastes ask for text: left to pick, wl-paste hands over an image's PNG bytes,
-- which p then put in the buffer as binary. With only an image there's no text,
-- so p errors instead; markdown's p pastes the image (plugins/img-clip.lua).
local osc52 = vim.env.HERDR_ENV or vim.env.SSH_TTY
vim.g.clipboard = {
  name = osc52 and "osc52-copy-wl-paste" or "wl-clipboard-timeout",
  copy = osc52 and {
    ["+"] = require("vim.ui.clipboard.osc52").copy("+"),
    ["*"] = require("vim.ui.clipboard.osc52").copy("*"),
  } or {
    ["+"] = { "wl-copy", "--type", "text/plain" },
    ["*"] = { "wl-copy", "--primary", "--type", "text/plain" },
  },
  paste = {
    ["+"] = { "timeout", "1", "wl-paste", "--no-newline", "--type", "text" },
    ["*"] = { "timeout", "1", "wl-paste", "--no-newline", "--primary", "--type", "text" },
  },
  cache_enabled = 1,
}
