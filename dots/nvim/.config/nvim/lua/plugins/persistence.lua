-- LazyVim's <leader>ql loads the newest session anywhere, so nvim opened in one
-- project came up in another. Here it loads this directory's session, as qs does.
-- Only a bare `nvim` saves a session. Started with files (Claude's Ctrl-G
-- prompt edit, sops edit, git commit) it would save that temp file as the cwd's
-- session, as a prompt edit in ~/polaris did to the notes bind's; under /tmp too.
return {
  "folke/persistence.nvim",
  config = function(_, opts)
    local persistence = require("persistence")
    persistence.setup(opts)
    if vim.fn.argc(-1) > 0 or vim.fn.getcwd():find("^/tmp/") then
      persistence.stop()
    end
  end,
  keys = {
    {
      "<leader>ql",
      function()
        require("persistence").load()
      end,
      desc = "Restore Session (cwd)",
    },
  },
}
