-- CSV and TSV files open as a table: columns aligned with virtual text (the file
-- itself is untouched), each column its own colour, the header row pinned while
-- scrolling. :CsvViewToggle shows the raw text; :CsvViewInfo the detected layout.

-- The count of leading # lines with no delimiter in them: prose above the
-- table, laid out as comments. A # line that does split into fields is the
-- table's header written as a comment (`# id<TAB>name`), so it stays a row
-- and can be pinned.
local function leading_comments(buf, delims)
  local n = 0
  for _, line in ipairs(vim.api.nvim_buf_get_lines(buf, 0, 100, false)) do
    if not vim.startswith(line, "#") or line:find(delims) then
      break
    end
    n = n + 1
  end
  return n > 0 and n or nil
end

-- csvview draws its pinned header and columns as floats showing the csv buffer
-- itself, and a new window copies the window options of one already showing
-- that buffer, a local 'winbar' included: the prompt pane's top window gives a
-- file it shows one. A 1-line float has no room for a winbar, so nvim_open_win
-- creates the float and then fails with E36; csvview never learns its id, and
-- every redraw leaves another stale header on screen. So while csvview redraws,
-- each float opens a line taller, drops the inherited winbar, and shrinks back.
local function open_without_winbar(fn)
  return function(...)
    local open = vim.api.nvim_open_win
    vim.api.nvim_open_win = function(buf, enter, config)
      local win = open(buf, enter, vim.tbl_extend("force", config, { height = config.height + 1 }))
      vim.wo[win][0].winbar = ""
      vim.api.nvim_win_set_config(win, { height = config.height })
      return win
    end
    local ok, err = pcall(fn, ...)
    vim.api.nvim_open_win = open
    if not ok then
      error(err, 0)
    end
  end
end

return {
  "hat0uma/csvview.nvim",
  cmd = { "CsvViewEnable", "CsvViewDisable", "CsvViewToggle", "CsvViewInfo" },
  init = function()
    vim.api.nvim_create_autocmd("FileType", {
      group = vim.api.nvim_create_augroup("csvview_auto", { clear = true }),
      pattern = { "csv", "tsv" },
      callback = function(ev)
        local delims = vim.bo[ev.buf].filetype == "tsv" and "\t" or "[,;|\t]"
        require("csvview").enable(ev.buf, { parser = { comment_lines = leading_comments(ev.buf, delims) } })
      end,
    })
  end,
  config = function(_, opts)
    require("csvview").setup(opts)
    for _, name in ipairs({ "csvview.sticky_header", "csvview.sticky_columns" }) do
      local overlay = require(name)
      overlay.redraw = open_without_winbar(overlay.redraw)
    end

    -- Snacks.bufdelete (<leader>bd and kin) puts another buffer in every window
    -- showing the deleted one, csvview's floats included. In the prompt pane
    -- that buffer is the reply, whose winbar won't fit a 1-line float, so the
    -- swap failed with E36 before the buffer was deleted. Close the floats
    -- first; csvview opens them again on its next redraw where still wanted.
    local delete = Snacks.bufdelete.delete
    Snacks.bufdelete.delete = function(...)
      for _, win in ipairs(vim.api.nvim_list_wins()) do
        if vim.w[win].csvview_sticky_header_win or vim.w[win].csvview_sticky_columns_win then
          pcall(vim.api.nvim_win_close, win, true)
        end
      end
      return delete(...)
    end
  end,
  opts = {
    parser = {
      -- Only tsv is fixed: a .csv is sniffed, so ;-separated exports from
      -- European spreadsheets line up too.
      delimiter = { ft = { tsv = "\t" } },
    },
    view = {
      display_mode = "border",
      sticky_columns = { enabled = true }, -- first column (usually the key) stays put scrolling right
    },
    keymaps = {
      -- In these buffers f means field, not function (mini.ai's meaning elsewhere).
      textobject_field_inner = { "if", mode = { "o", "x" } },
      textobject_field_outer = { "af", mode = { "o", "x" } },
      -- Spreadsheet movement between cells.
      jump_next_field_end = { "<Tab>", mode = { "n", "v" } },
      jump_prev_field_end = { "<S-Tab>", mode = { "n", "v" } },
      jump_next_row = { "<Enter>", mode = { "n", "v" } },
      jump_prev_row = { "<S-Enter>", mode = { "n", "v" } },
    },
  },
}
