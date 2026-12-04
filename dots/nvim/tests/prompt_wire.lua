-- Tests for config.prompt_wire, run by the flake check `nvim-prompt-table`:
--   nvim --headless -u NONE -l tests/prompt_wire.lua <nvim config dir>
local wire = dofile(arg[1] .. "/lua/config/prompt_wire.lua").wire

local failed = 0
local function eq(name, got, want)
	if got ~= want then
		failed = failed + 1
		print(("FAIL %s\n  got:  %s\n  want: %s"):format(name, vim.inspect(got), vim.inspect(want)))
	end
end

local png = "/run/user/1000/claude-prompt-images/2026-11-26-00-10-24.png"
eq("leading embed", wire("![](" .. png .. ")"), png)
eq("leading embed with text", wire("![](" .. png .. ")\nwhat is this"), png .. "\nwhat is this")
eq("leading embed with alt", wire("![shot](" .. png .. ") hi"), png .. " hi")
eq("bash command kept", wire("!ls"), "!ls")
eq("bash command with brackets kept", wire("!echo '[](x)'"), "!echo '[](x)'")
eq("later embed kept", wire("see ![](" .. png .. ")"), "see ![](" .. png .. ")")
eq("plain text kept", wire("hello"), "hello")

if failed > 0 then
	os.exit(1)
end
