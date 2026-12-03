-- CSV and TSV files open as a table: columns aligned with virtual text (the file
-- itself is untouched), each column its own colour, the header row pinned while
-- scrolling. :CsvViewToggle shows the raw text; :CsvViewInfo the detected layout.
return {
  "hat0uma/csvview.nvim",
  cmd = { "CsvViewEnable", "CsvViewDisable", "CsvViewToggle", "CsvViewInfo" },
  init = function()
    vim.api.nvim_create_autocmd("FileType", {
      group = vim.api.nvim_create_augroup("csvview_auto", { clear = true }),
      pattern = { "csv", "tsv" },
      callback = function(ev)
        require("csvview").enable(ev.buf)
      end,
    })
  end,
  opts = {
    parser = {
      -- Only tsv is fixed: a .csv is sniffed, so ;-separated exports from
      -- European spreadsheets line up too.
      delimiter = { ft = { tsv = "\t" } },
      comments = { "#" },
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
