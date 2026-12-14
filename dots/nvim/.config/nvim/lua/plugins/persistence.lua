-- LazyVim's <leader>ql loads the newest session anywhere, so nvim opened in one
-- project came up in another. Here it loads this directory's session, as qs does.
-- Only a bare `nvim` saves a session. Started with files (Claude's Ctrl-G
-- prompt edit, sops edit, git commit) it would save that temp file as the cwd's
-- session, as a prompt edit in ~/polaris did to the notes bind's; under /tmp too.
-- A session never keeps the prompt pane's buffers (lua/config/prompt.lua's
-- "Claude" reply view, its drafts) or anything else under /tmp/: they are wiped
-- after a load as well as before a save, or a session holding them saves them back.
local function under_tmp(path)
  return path:find("^/tmp/") ~= nil
end

local function drop_transient_buffers()
  for _, buf in ipairs(vim.api.nvim_list_bufs()) do
    local name = vim.api.nvim_buf_get_name(buf)
    local reply = vim.fs.basename(name) == "Claude" and vim.fn.filereadable(name) == 0
    if reply or under_tmp(name) then
      pcall(vim.api.nvim_buf_delete, buf, { force = true })
    end
  end
  local args = vim.fn.argv(-1) --[[@as string[] ]]
  for _, arg in ipairs(args) do
    if under_tmp(vim.fn.fnamemodify(arg, ":p")) then
      pcall(vim.cmd.argdelete, vim.fn.fnameescape(arg))
    end
  end
end

return {
  "folke/persistence.nvim",
  config = function(_, opts)
    local persistence = require("persistence")
    persistence.setup(opts)
    if vim.fn.argc(-1) > 0 or under_tmp(vim.fn.getcwd()) then
      persistence.stop()
    end
    vim.api.nvim_create_autocmd("User", {
      pattern = { "PersistenceSavePre", "PersistenceLoadPost" },
      callback = drop_transient_buffers,
    })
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
