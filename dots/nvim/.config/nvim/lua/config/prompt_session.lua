-- Which Claude session runs in a herdr pane, from Claude's own records
-- (<config dir>/sessions/<pid>.json) of its live processes. herdr's agent_session can go
-- stale: a fresh Claude started in a pane whose last one had none (csend's fallback,
-- prefix+u on an empty session) is never picked up by herdr, which keeps the old id, so
-- the reply never updates. herdr's id is the fallback, for a Claude without the record.
--
-- A record names its pane only through its process's environment, and a pane id is
-- unique only within one herdr server: each session (personal, work, config) numbers
-- its own, so the work server's w6:p1 and the personal one's are different panes. So a
-- process counts only when its HERDR_PANE_ID and HERDR_SOCKET_PATH both match. A record
-- whose pid has died, or now belongs to another process (its procStart, the clock-tick
-- start time /proc/<pid>/stat gives, no longer matching), is never chosen.
local M = {}

-- The live process behind a pid: its environment and its start time, nil once it's gone.
---@return { env: string, start: string }?
local function process(pid)
  local env_fh = io.open("/proc/" .. pid .. "/environ", "rb")
  local stat_fh = io.open("/proc/" .. pid .. "/stat", "rb")
  local env, stat = env_fh and env_fh:read("*a"), stat_fh and stat_fh:read("*a")
  if env_fh then
    env_fh:close()
  end
  if stat_fh then
    stat_fh:close()
  end
  -- The command name can hold spaces and parens, so fields count from the last ")":
  -- starttime is field 22, the 20th after it.
  local start = stat and vim.split(vim.trim(stat:match(".*%)(.*)$") or ""), " +")[20]
  return env and start and { env = env, start = start } or nil
end

local function env_has(env, name, value)
  return ("\0" .. env):find("\0" .. name .. "=" .. value .. "\0", 1, true) ~= nil
end

-- The choice, on data already read, so it can be tested without live processes.
---@param records { pid: string, record: table?, unreadable: boolean? }[] the records on disk
---@param procs table<string, { env: string, start: string }> live processes by pid
---@param pane string the pane's HERDR_PANE_ID
---@param socket string? the herdr server's HERDR_SOCKET_PATH; nil matches any
---@return string? session the newest matching record's session id
---@return boolean claimed whether a live process in the pane has a record at all, read or not
function M.choose(records, procs, pane, socket)
  local found, started, claimed = nil, -1, false
  for _, entry in ipairs(records) do
    local proc = procs[entry.pid]
    if
      proc
      and env_has(proc.env, "HERDR_PANE_ID", pane)
      and (not socket or env_has(proc.env, "HERDR_SOCKET_PATH", socket))
    then
      local record = entry.record
      if entry.unreadable then
        claimed = true -- caught mid-write: the pane's Claude is known, its session isn't
      elseif
        type(record) == "table"
        and record.sessionId
        and (record.procStart == nil or tostring(record.procStart) == proc.start)
      then
        claimed = true
        if (record.startedAt or 0) > started then
          found, started = record.sessionId, record.startedAt or 0
        end
      end
    end
  end
  return found, claimed
end

-- The session running in a pane from `herdr pane list`: its record's, else herdr's.
-- nil while the pane's Claude has a record caught mid-write, so a lookup in that
-- moment doesn't jump to herdr's possibly stale id.
---@param agent table a pane from `herdr pane list`
---@return string?
function M.of(agent)
  local records, procs = {}, {}
  for _, file in ipairs(vim.fn.glob("~/.claude*/sessions/*.json", false, true)) do
    local pid = vim.fn.fnamemodify(file, ":t:r")
    procs[pid] = procs[pid] or process(pid)
    if procs[pid] then
      local ok, record = pcall(function()
        return vim.json.decode(table.concat(vim.fn.readfile(file), "\n"))
      end)
      table.insert(records, { pid = pid, record = ok and record or nil, unreadable = not ok })
    end
  end
  local found, claimed = M.choose(records, procs, agent.pane_id, vim.env.HERDR_SOCKET_PATH)
  if found or claimed then
    return found
  end
  return vim.tbl_get(agent, "agent_session", "value")
end

return M
