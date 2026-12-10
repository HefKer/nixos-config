return {
  "mikavilpas/yazi.nvim",
  version = "*",
  cmd = "Yazi",
  dependencies = { { "nvim-lua/plenary.nvim", lazy = true } },
  keys = {
    { "<leader>fy", "<cmd>Yazi<cr>", desc = "Yazi (current file)" },
  },
  opts = {},
}
