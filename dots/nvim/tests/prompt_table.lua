-- Tests for config.prompt_table, run by the flake check `nvim-prompt-table`:
--   nvim --headless -u NONE -l tests/prompt_table.lua <nvim config dir>
-- dofile, not require: require searches the runtimepath, which holds ~/.config/nvim
local tables = dofile(arg[1] .. "/lua/config/prompt_table.lua")

local failed = 0
local function eq(name, got, want)
	if not vim.deep_equal(got, want) then
		failed = failed + 1
		print(("FAIL %s\n  got:  %s\n  want: %s"):format(name, vim.inspect(got), vim.inspect(want)))
	end
end

local lines = {
	"Intro.",
	"",
	"| Name | Note |",
	"|------|------|",
	"| a | short |",
	"| b | " .. ("long words wrapping "):rep(6) .. "|",
	"",
	"Outro.",
}
local header, delim = lines[3], lines[4]
local drawn = tables.render(lines, 40)
local shown = { lines = lines, source = drawn.source, line = drawn.line }

-- viewer rows by what they draw
local rules, head, row_a, row_b = {}, {}, {}, {}
for row in ipairs(drawn.lines) do
	local line = drawn.line[row]
	if drawn.source[row] and not line then
		table.insert(rules, row)
	elseif line == 3 then
		table.insert(head, row)
	elseif line == 5 then
		table.insert(row_a, row)
	elseif line == 6 then
		table.insert(row_b, row)
	end
end
eq("three rules", #rules, 3)
eq("one header line", #head, 1)
eq("row a on one line", #row_a, 1)
eq("row b wraps", #row_b > 1, true)

local whole = vim.list_slice(lines, 3, 6)
eq("body row", tables.row_source(shown, row_a[1]), { header, delim, lines[5] })
for _, row in ipairs(row_b) do
	eq("wrapped row line " .. row, tables.row_source(shown, row), { header, delim, lines[6] })
end
eq("header", tables.row_source(shown, head[1]), whole)
for _, row in ipairs(rules) do
	eq("rule " .. row, tables.row_source(shown, row), whole)
end
eq("off a table", tables.row_source(shown, 1), nil)

-- a selection inside one cell: just its text
local esc_lines = {
	"| Name | Note |",
	"|------|------|",
	"| Anker | a_b " .. ("wrap me "):rep(8) .. "|",
}
local esc = tables.render(esc_lines, 40, { escape = true })
local eshown = { lines = esc_lines, source = esc.source, line = esc.line, cells = esc.cells, escaped = esc.escaped }
local body = {}
for row in ipairs(esc.lines) do
	if esc.line[row] == 3 then
		table.insert(body, row)
	end
end
eq("escaped row wraps", #body > 1, true)
local function cell(from, to)
	return tables.cell_text(eshown, vim.list_slice(esc.lines, from[1], to[1]), from, to)
end
local r1, text1 = body[1], esc.lines[body[1]]
local s = text1:find("Anker", 1, true) - 1
eq("word in a cell", cell({ r1, s }, { r1, s + 4 }), "Anker")
eq("part of a word", cell({ r1, s + 1 }, { r1, s + 2 }), "nk")
local note = esc.cells[r1][2]
local last = body[#body]
eq(
	"whole wrapped cell, escapes undone",
	cell({ r1, note[1] }, { last, esc.cells[last][2][2] - 1 }),
	"a_b " .. vim.trim(("wrap me "):rep(8))
)
eq("across a border", cell({ r1, s }, { r1, note[1] + 2 }), nil)
eq("across rows", cell({ body[1] - 2, 1 }, { r1, s }), nil)
eq("on a rule", cell({ 1, 3 }, { 1, 5 }), nil)
eq("onto the border", cell({ r1, s }, { r1, note[1] }), nil)

-- a word too wide for its column is cut across lines, and comes back whole
local long = ("x"):rep(30) .. "_y"
local cut_lines = { "| K | V |", "|---|---|", "| k | " .. long .. " |" }
local cutd = tables.render(cut_lines, 20, { escape = true })
local cshown = { line = cutd.line, cells = cutd.cells, escaped = cutd.escaped }
local crows = {}
for row in ipairs(cutd.lines) do
	if cutd.line[row] == 3 then
		table.insert(crows, row)
	end
end
eq("long word cut", #crows > 1, true)
local cf, cl = crows[1], crows[#crows]
eq(
	"cut word joined without a space",
	tables.cell_text(
		cshown,
		vim.list_slice(cutd.lines, cf, cl),
		{ cf, cutd.cells[cf][2][1] },
		{ cl, cutd.cells[cl][2][2] - 1 }
	),
	long
)

-- the marks nvim gives a yank, and the visual positions the quote key reads, fit cell_text
local buf = vim.api.nvim_create_buf(false, true)
vim.api.nvim_set_current_buf(buf)
vim.api.nvim_buf_set_lines(buf, 0, -1, false, esc.lines)
local yanked
vim.api.nvim_create_autocmd("TextYankPost", {
	buffer = buf,
	callback = function()
		if vim.v.event.regtype == "v" then
			yanked = cell(vim.api.nvim_buf_get_mark(0, "["), vim.api.nvim_buf_get_mark(0, "]"))
		end
	end,
})
vim.api.nvim_win_set_cursor(0, { r1, s + 2 })
vim.cmd("normal! viwy")
eq("viw y", yanked, "Anker")
yanked = nil
vim.cmd("normal! Vy")
eq("V y is left to the whole-table path", yanked, nil)
local quoted
vim.keymap.set("x", "Q", function()
	local v, cur = vim.fn.getpos("v"), vim.fn.getpos(".")
	quoted = cell({ v[2], v[3] - 1 }, { cur[2], cur[3] - 1 })
end)
vim.api.nvim_win_set_cursor(0, { r1, s })
vim.api.nvim_feedkeys(vim.keycode("veQ<Esc>"), "x", false)
eq("visual quote", quoted, "Anker")

if failed > 0 then
	os.exit(1)
end
print("prompt_table: ok")
