-- Tests for config.prompt_session's choice of the session running in a pane, run by the
-- flake check `nvim-prompt-table`:
--   nvim --headless -u NONE -l tests/prompt_session.lua <nvim config dir>
-- Fixed records and process data, no live processes.
local choose = dofile(arg[1] .. "/lua/config/prompt_session.lua").choose

local failed = 0
local function eq(name, got, want)
	if not vim.deep_equal(got, want) then
		failed = failed + 1
		print(("FAIL %s\n  got:  %s\n  want: %s"):format(name, vim.inspect(got), vim.inspect(want)))
	end
end

local work = "/home/u/.config/herdr/sessions/work/herdr.sock"
local personal = "/home/u/.config/herdr/sessions/personal/herdr.sock"
local function env(pane, socket)
	return table.concat({ "HOME=/home/u", "HERDR_PANE_ID=" .. pane, "HERDR_SOCKET_PATH=" .. socket, "" }, "\0")
end
local function record(pid, session, started, proc_start)
	return {
		pid = pid,
		record = { pid = tonumber(pid), sessionId = session, startedAt = started, procStart = proc_start },
	}
end
local function pick(records, procs, pane, socket)
	return { choose(records, procs, pane, socket) }
end

-- The reported case: the personal server's Claude sits in its own w6:p1, the work
-- server's pane w6:p1 has just had its Claude quit. The work prompt pane must not take it.
local polaris = { ["14001"] = { env = env("w6:p1", personal), start = "8268" } }
eq(
	"another herdr server's pane with the same id",
	pick({ record("14001", "polaris", 100, "8268") }, polaris, "w6:p1", work),
	{ nil, false }
)
local both = { ["14001"] = polaris["14001"], ["900"] = { env = env("w6:p1", work), start = "500" } }
eq(
	"the own server's Claude, though older",
	pick({ record("14001", "polaris", 200, "8268"), record("900", "events", 100, "500") }, both, "w6:p1", work),
	{ "events", true }
)

eq("dead process", pick({ record("42", "old", 100, "7") }, {}, "w1:p1", work), { nil, false })
eq(
	"pid reused by another process",
	pick({ record("42", "old", 100, "7") }, { ["42"] = { env = env("w1:p1", work), start = "99" } }, "w1:p1", work),
	{ nil, false }
)
eq(
	"live process",
	pick({ record("42", "now", 100, "7") }, { ["42"] = { env = env("w1:p1", work), start = "7" } }, "w1:p1", work),
	{ "now", true }
)
eq(
	"another pane",
	pick({ record("42", "now", 100, "7") }, { ["42"] = { env = env("w1:p2", work), start = "7" } }, "w1:p1", work),
	{ nil, false }
)
eq(
	"pane id a prefix of another",
	pick({ record("42", "now", 100, "7") }, { ["42"] = { env = env("w1:p10", work), start = "7" } }, "w1:p1", work),
	{ nil, false }
)
local two = { ["1"] = { env = env("w1:p1", work), start = "1" }, ["2"] = { env = env("w1:p1", work), start = "2" } }
eq(
	"newest of two in the pane",
	pick({ record("2", "new", 200, "2"), record("1", "old", 100, "1") }, two, "w1:p1", work),
	{ "new", true }
)
eq(
	"a record caught mid-write claims the pane",
	pick({ { pid = "1", unreadable = true } }, { ["1"] = two["1"] }, "w1:p1", work),
	{ nil, true }
)
eq(
	"no socket to compare: the pane id alone",
	pick({ record("14001", "polaris", 100, "8268") }, polaris, "w6:p1", nil),
	{ "polaris", true }
)

if failed > 0 then
	os.exit(1)
end
