-- yazi as a float over the editor, started on the current file. Uses the
-- user's own yazi config; the snacks explorer (<leader>e) stays as it is.
return {
  "mikavilpas/yazi.nvim",
  version = "*",
  cmd = "Yazi",
  dependencies = { { "nvim-lua/plenary.nvim", lazy = true } },
  keys = {
    { "<leader>fy", "<cmd>Yazi<cr>", desc = "Yazi (current file)" },
  },
  ---@type YaziConfig | {}
  opts = {},
}
