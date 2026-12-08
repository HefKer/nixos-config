-- Tests for config.prompt's reply viewer keeping your place when a file covers it, run
-- by the flake check `nvim-prompt-table`:
--   nvim --headless -u NONE -l tests/prompt_view.lua <nvim config dir>
-- Opens a real prompt pane on a fake transcript, with herdr stubbed out.
local home = vim.fn.tempname()
vim.env.HOME = home -- the transcript is looked up under ~/.claude*/projects
vim.env.XDG_STATE_HOME = home .. "/state" -- drafts
vim.env.HERDR_PANE_ID = nil -- no socket
-- A herdr that knows no panes, in place of any real one.
vim.fn.mkdir(home .. "/bin", "p")
vim.fn.writefile({ "#!/bin/sh", "exit 1" }, home .. "/bin/herdr")
vim.fn.setfperm(home .. "/bin/herdr", "rwx------")
vim.env.PATH = home .. "/bin:" .. vim.env.PATH
vim.opt.rtp:prepend(arg[1])
vim.o.lines, vim.o.columns = 50, 100
vim.o.hidden = true

local dir = home .. "/.claude/projects/p"
vim.fn.mkdir(dir, "p")
local transcript = dir .. "/s.jsonl"
local function you(text)
	return vim.json.encode({ type = "user", message = { content = text } })
end
local function reply(id, text)
	return vim.json.encode({
		type = "assistant",
		message = { id = id, stop_reason = "end_turn", content = { { type = "text", text = text } } },
	})
end
local paras = {}
for i = 1, 300 do
	paras[i] = "line " .. i
end
-- A task list as long as the reply, so a reply's place put back on it would show.
local todos = {}
for i = 1, 300 do
	todos[i] = { content = "task " .. i, status = "pending" }
end
local todo_write = vim.json.encode({
	type = "assistant",
	message = {
		id = "t",
		stop_reason = "tool_use",
		content = { { type = "tool_use", id = "c", name = "TodoWrite", input = { todos = todos } } },
	},
})
vim.fn.writefile({ you("hi"), todo_write, reply("a", table.concat(paras, "\n\n")) }, transcript)
local file = home .. "/file.txt"
local file_lines = {}
for i = 1, 500 do
	file_lines[i] = "f" .. i
end
vim.fn.writefile(file_lines, file)

local prompt = require("config.prompt")
prompt.find_agent = function()
	return { session = "s" }
end
prompt.transcript_async = function() end -- no polling
vim.cmd.edit(home .. "/prompt.md")
prompt.open()
vim.cmd.stopinsert()
local pwin = vim.api.nvim_get_current_win()
local draft = vim.api.nvim_get_current_buf()
local viewer = vim.fn.win_getid(1)
local claude = vim.api.nvim_win_get_buf(viewer)

local failed = 0
local function eq(name, got, want)
	if not vim.deep_equal(got, want) then
		failed = failed + 1
		print(("FAIL %s\n  got:  %s\n  want: %s"):format(name, vim.inspect(got), vim.inspect(want)))
	end
end
local function at()
	local v = vim.api.nvim_win_call(viewer, vim.fn.winsaveview)
	return { buf = vim.api.nvim_win_get_buf(viewer), lnum = v.lnum, top = v.topline }
end

vim.api.nvim_set_current_win(viewer)
vim.fn.winrestview({ lnum = 200, topline = 180 })
local reading = { buf = claude, lnum = 200, top = 180 }

vim.cmd.edit(file)
local fbuf = vim.api.nvim_get_current_buf()
vim.fn.winrestview({ lnum = 300, topline = 290 })
vim.cmd.buffer(claude)
eq("back by :buffer", at(), reading)

for i = 1, 3 do
	vim.cmd.bnext()
	eq("file keeps its line " .. i, at().lnum, 300)
	vim.cmd.bprevious()
	eq("back by cycling " .. i, at(), reading)
end

-- A picker opens the file in the prompt window; the pane moves it up over the reply.
vim.api.nvim_win_set_buf(pwin, fbuf)
vim.wait(1000, function() -- the swap is scheduled
	return vim.api.nvim_win_get_buf(viewer) == fbuf
end)
eq("picker puts the file over the reply", at().buf, fbuf)
eq("picker leaves the draft below", vim.api.nvim_win_get_buf(pwin), draft)
vim.api.nvim_win_set_buf(viewer, claude)
eq("back after a picker", at(), reading)

vim.cmd.edit(file)
vim.cmd.execute([["normal! \<C-o>"]])
eq("back by the jump list", at(), reading)

-- The task list, opened from the prompt while the file covers the reply, comes
-- back at its top, not at the reply's line.
vim.cmd.edit(file)
vim.api.nvim_win_call(pwin, function()
	vim.fn.maparg("<leader>ak", "n", false, true).callback()
end)
vim.cmd.buffer(claude)
eq("task list shown from its top", at(), { buf = claude, lnum = 1, top = 1 })
eq("task list shown", vim.api.nvim_buf_get_lines(claude, 0, 1, false)[1], "- [ ] task 1")
vim.api.nvim_win_call(pwin, function()
	vim.fn.maparg("<leader>ak", "n", false, true).callback()
end)
vim.fn.winrestview({ lnum = 200, topline = 180 })

-- A reply that lands while the file covers the viewer is still unseen: coming back
-- shows it from its top, as before.
vim.cmd.edit(file)
vim.fn.writefile({ you("more"), reply("b", table.concat(paras, "\n\n")) }, transcript, "a")
local notified
vim.notify = function(msg)
	notified = msg
end
vim.api.nvim_exec_autocmds("FocusGained", {})
eq("new reply notified", notified, "Claude replied · <leader>ar to show")
vim.cmd.buffer(claude)
eq("new reply shown from its top", at(), { buf = claude, lnum = 1, top = 1 })

if failed > 0 then
	os.exit(1)
end
os.exit(0)
