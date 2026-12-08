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

-- links in a cell: their text drawn and measured, styled, with each its own target
local link_lines = {
	"| Shop | Where |",
	"|------|-------|",
	"| [本屋の本屋](https://example.com/f) | [Amazon](https://example.com/a) / [other](https://example.com/b) |",
	'| y | ![a picture](https://example.com/g) [spaced](<https://example.com/h i> "title") |',
	"| x | [a link whose text wraps](https://example.com/c) and <https://example.com/d>, https://example.com/e. |",
}
local ld = tables.render(link_lines, 30, { escape = true })
local lshown = { lines = link_lines, source = ld.source, line = ld.line }
local width
for row, text in ipairs(ld.lines) do
	width = width or vim.fn.strdisplaywidth(text)
	eq("grid aligned, row " .. row, vim.fn.strdisplaywidth(text), width)
	eq("no link syntax, row " .. row, text:find("](", 1, true), nil)
end
eq("grid fits", width <= 30, true)
-- the url under byte `col` of viewer row `row`, as gx reads it from the extmarks
local function url_at(row, col)
	for _, m in ipairs(ld.marks) do
		if m[1] == row - 1 and m[2] <= col and col < m[3] and m[6] then
			return m[6], m[4]
		end
	end
end
local function find(text)
	for row, line in ipairs(ld.lines) do
		local s = line:find(text, 1, true)
		if s then
			return row, s - 1
		end
	end
end
local ar, ac = find("Amazon")
eq("first link", { url_at(ar, ac + 2) }, { "https://example.com/a", "@markup.link.label.markdown_inline" })
local orow, ocol = find("other")
eq("second link", url_at(orow, ocol), "https://example.com/b")
eq("slash between is plain", url_at(ar, ac + #"Amazon" + 1), nil)
local wrapped = {}
for _, word in ipairs({ "link", "whose", "text", "wraps" }) do
	local r, c = find(word)
	wrapped[r] = true
	eq("wrapped link word " .. word, url_at(r, c), "https://example.com/c")
end
eq("link text wraps", vim.tbl_count(wrapped) > 1, true)
-- both cut at the column edge, the cut's halves on two lines
local dr, dc = find("/d,")
eq("autolink", { url_at(dr, dc) }, { "https://example.com/d", "@markup.link.url.markdown_inline" })
eq("autolink's first half", url_at(dr - 1, ld.lines[dr - 1]:find("https", 1, true) - 1), "https://example.com/d")
eq("comma after it is plain", url_at(dr, dc + 2), nil)
local er, ec = find("/e.")
eq("bare url", url_at(er, ec), "https://example.com/e")
eq("period after it is plain", url_at(er, ec + 2), nil)
-- gx reads the target from the extmark under the cursor
local lbuf = vim.api.nvim_create_buf(false, true)
vim.api.nvim_set_current_buf(lbuf)
vim.api.nvim_buf_set_lines(lbuf, 0, -1, false, ld.lines)
local lns = vim.api.nvim_create_namespace("links")
for _, m in ipairs(ld.marks) do
	vim.api.nvim_buf_set_extmark(lbuf, lns, m[1], m[2], { end_col = m[3], hl_group = m[4], url = m[6] })
end
vim.api.nvim_win_set_cursor(0, { orow, ocol + 1 })
eq("gx on a link", vim.ui._get_urls(), { "https://example.com/b" })
local fr, fc = find("本屋の")
eq("wide link text", url_at(fr, fc + 3), "https://example.com/f")
local pr, pc = find("picture")
eq("image as a link, no !", { url_at(pr, pc), ld.lines[pr]:find("!", 1, true) }, { "https://example.com/g", nil })
local sr, sc = find("spaced")
eq("<> destination with a space", url_at(sr, sc), "https://example.com/h i")
eq("row source keeps targets", tables.row_source(lshown, ar), { link_lines[1], link_lines[2], link_lines[3] })

if failed > 0 then
	os.exit(1)
end
print("prompt_table: ok")
