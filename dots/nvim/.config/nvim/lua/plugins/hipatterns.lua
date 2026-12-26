-- LazyVim's mini-hipatterns extra reads `#` plus three hex digits as a short CSS
-- color, so in prose an issue number like #323 gets a swatch. Skip that one
-- highlighter there; six-digit colors are `hex_color`'s and stay.
local prose = { markdown = true, text = true, gitcommit = true }

return {
  "nvim-mini/mini.hipatterns",
  opts = function(_, opts)
    local shorthand = opts.highlighters.shorthand
    local pattern = shorthand.pattern
    shorthand.pattern = function(buf_id)
      -- nil skips the buffer
      -- first part of a compound filetype, like markdown.gh
      if not prose[vim.bo[buf_id].filetype:match("^[^.]*")] then
        return pattern
      end
    end
  end,
}
