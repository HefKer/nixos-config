-- The backlog capture (`backlog prompt`, Mod+B): nvim in a floating window on
-- one idea, its first line the issue's title and the rest its body. The script
-- starts it with `-c "lua require('config.backlog').start()"` and these from env:
--   BACKLOG_RESULT   file this writes on leaving: "file", or "draft"
--   BACKLOG_IMAGES   directory pasted images are saved in (plugins/img-clip.lua)
--   BACKLOG_PROJECT  the project, for the winbar
-- Quitting right after a write (:wq, ZZ) files the text; quitting any other way
-- (:q!, a closed window) writes the buffer back and keeps it as the draft. An
-- emptied buffer discards it either way.
local M = {}

function M.start()
  local buf = vim.api.nvim_get_current_buf()
  local result = vim.env.BACKLOG_RESULT
  vim.b[buf].backlog_images = vim.env.BACKLOG_IMAGES
  -- The title line isn't Markdown, so no formatter may rewrite it on :w.
  vim.b[buf].autoformat = false
  vim.wo.winbar = ("backlog → %s   first line: title   :wq file · :q! keep draft · empty: discard"):format(
    vim.env.BACKLOG_PROJECT or "?"
  )

  local written = false
  local leaving ---@type { filed: boolean, lines: string[] }? the buffer as the last quit found it
  local function snapshot()
    if vim.api.nvim_buf_is_loaded(buf) then
      leaving = { filed = written and not vim.bo[buf].modified, lines = vim.api.nvim_buf_get_lines(buf, 0, -1, false) }
    end
  end
  vim.api.nvim_create_autocmd("BufWritePost", {
    buffer = buf,
    callback = function()
      written = true
    end,
  })
  -- By VimLeavePre a :wq has unloaded the buffer, so it is read on the way out.
  vim.api.nvim_create_autocmd("QuitPre", { callback = snapshot })
  vim.api.nvim_create_autocmd("VimLeavePre", {
    once = true,
    callback = function()
      snapshot()
      if not result or not leaving then
        return
      end
      if not leaving.filed then
        vim.fn.writefile(leaving.lines, vim.api.nvim_buf_get_name(buf))
      end
      vim.fn.writefile({ leaving.filed and "file" or "draft" }, result)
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
