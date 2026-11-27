-- Options are automatically loaded before lazy.nvim startup
-- Default options that are always set: https://github.com/LazyVim/LazyVim/blob/main/lua/lazyvim/config/options.lua
-- Add any additional options here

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
vim.g.clipboard = {
  name = "wl-clipboard-timeout",
  copy = {
    ["+"] = { "wl-copy", "--type", "text/plain" },
    ["*"] = { "wl-copy", "--primary", "--type", "text/plain" },
  },
  paste = {
    ["+"] = { "timeout", "1", "wl-paste", "--no-newline" },
    ["*"] = { "timeout", "1", "wl-paste", "--no-newline", "--primary" },
  },
  cache_enabled = 1,
}
