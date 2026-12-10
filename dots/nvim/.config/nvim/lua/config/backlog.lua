-- The backlog capture (`backlog prompt`, Mod+B): nvim in a floating window on
-- one idea, its first line the issue's title and the rest its body. The script
-- starts it with `-c "lua require('config.backlog').start()"` and these from env:
--   BACKLOG_RESULT   file this writes "file" to when :wq/ZZ leaves right after a write
--   BACKLOG_DRAFT    file the buffer is copied to on every change, the draft when not filed
--   BACKLOG_IMAGES   directory pasted images are saved in (plugins/img-clip.lua)
--   BACKLOG_PROJECT  the project, for the winbar
-- The draft is kept as typing goes, since closing the window kills only nvim's
-- UI: no VimLeavePre runs then, so nothing at exit can be relied on to save it.
local M = {}

function M.start()
  local buf = vim.api.nvim_get_current_buf()
  local result, draft = vim.env.BACKLOG_RESULT, vim.env.BACKLOG_DRAFT
  vim.b[buf].backlog_images = vim.env.BACKLOG_IMAGES
  -- The title line isn't Markdown, so no formatter may rewrite it on :w.
  vim.b[buf].autoformat = false
  vim.wo.winbar = ("backlog → %s   first line: title   :wq file · :q! keep draft · empty: discard"):format(
    vim.env.BACKLOG_PROJECT or "?"
  )

  local function keep()
    if draft and vim.api.nvim_buf_is_loaded(buf) then
      -- pcall: a late write after the script removed its directory is harmless.
      pcall(vim.fn.writefile, vim.api.nvim_buf_get_lines(buf, 0, -1, false), draft)
    end
  end
  local written, closed = false, false
  vim.api.nvim_create_autocmd({ "TextChanged", "TextChangedI", "BufWritePost" }, { buffer = buf, callback = keep })
  vim.api.nvim_create_autocmd("BufWritePost", {
    buffer = buf,
    callback = function()
      written = true
    end,
  })
  -- With its window closed nvim's server would outlive the UI; leave instead, as a draft.
  vim.api.nvim_create_autocmd("UILeave", {
    callback = function()
      if #vim.api.nvim_list_uis() == 0 then
        closed = true
        keep()
        vim.cmd("qa!")
      end
    end,
  })
  vim.api.nvim_create_autocmd("VimLeavePre", {
    once = true,
    callback = function()
      keep()
      if result and written and not closed and vim.api.nvim_buf_is_loaded(buf) and not vim.bo[buf].modified then
        pcall(vim.fn.writefile, { "file" }, result)
      end
    end,
  })

  if vim.api.nvim_buf_line_count(buf) == 1 and vim.api.nvim_buf_get_lines(buf, 0, 1, false)[1] == "" then
    vim.cmd.startinsert()
  else
    -- A reopened draft counts as unsaved, so ZZ writes and files it and :q
    -- asks for :q! (keep) or :wq (file) instead of quitting ambiguously.
    vim.bo[buf].modified = true
  end
end

return M
