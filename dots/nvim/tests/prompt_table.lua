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

if failed > 0 then
	os.exit(1)
end
print("prompt_table: ok")
