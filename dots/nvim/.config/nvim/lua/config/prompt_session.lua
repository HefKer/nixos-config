-- Which Claude session runs in a herdr pane, from Claude's own records
-- (<config dir>/sessions/<pid>.json) of its live processes. herdr's agent_session can go
-- stale: a fresh Claude started in a pane whose last one had none (csend's fallback,
-- prefix+u on an empty session) is never picked up by herdr, which keeps the old id, so
-- the reply never updates. herdr's id is the fallback, for a Claude without the record.
--
-- A record names its pane only through its process's environment, and a pane id is
-- unique only within one herdr server: each session (personal, work, config) numbers
-- its own panes. So a process counts only when its HERDR_PANE_ID and HERDR_SOCKET_PATH
-- both match. A record whose pid has died, or now belongs to another process (its
-- procStart, the clock-tick start time /proc/<pid>/stat gives, no longer matching), is
-- never chosen.
local M = {}

local function slurp(path)
  local fh = io.open(path, "rb")
  if not fh then
    return nil
  end
  local text = fh:read("*a")
  fh:close()
  return text
end

-- The live process behind a pid: its environment and its start time, nil once it's gone.
---@return { env: string, start: string }?
local function process(pid)
  local env, stat = slurp("/proc/" .. pid .. "/environ"), slurp("/proc/" .. pid .. "/stat")
  -- The command name can hold spaces and parens, so fields count from the last ")":
  -- starttime is field 22, the 20th after it.
  local start = stat and vim.split(vim.trim(stat:match(".*%)(.*)$") or ""), " +")[20]
  return env and start and { env = env, start = start } or nil
end

local function env_has(env, name, value)
  return ("\0" .. env):find("\0" .. name .. "=" .. value .. "\0", 1, true) ~= nil
end

---@param records { pid: string, record: table }[] the records on disk
---@param procs table<string, { env: string, start: string }> live processes by pid
---@param pane string the pane's HERDR_PANE_ID
---@param socket string? the herdr server's HERDR_SOCKET_PATH; nil matches any
---@return string? session the newest matching record's session id
function M.choose(records, procs, pane, socket)
  local found, started = nil, -1
  for _, entry in ipairs(records) do
    local proc, record = procs[entry.pid], entry.record
    if
      proc
      and env_has(proc.env, "HERDR_PANE_ID", pane)
      and (not socket or env_has(proc.env, "HERDR_SOCKET_PATH", socket))
      and type(record) == "table"
      and record.sessionId
      and tostring(record.procStart) == proc.start
      and (record.startedAt or 0) > started
    then
      found, started = record.sessionId, record.startedAt or 0
    end
  end
  return found
end

-- Claude rewrites its record as its status changes; a read caught mid-write is retried once.
local function read_record(file)
  for _ = 1, 2 do
    local ok, record = pcall(vim.json.decode, slurp(file) or "")
    if ok and type(record) == "table" then
      return record
    end
  end
end

-- The session running in a pane from `herdr pane list`: its record's, else herdr's.
---@param agent table a pane from `herdr pane list`
---@return string?
function M.of(agent)
  local records, procs = {}, {}
  for _, file in ipairs(vim.fn.glob("~/.claude*/sessions/*.json", false, true)) do
    local pid = vim.fn.fnamemodify(file, ":t:r")
    procs[pid] = procs[pid] or process(pid)
    local record = procs[pid] and read_record(file)
    if record then
      table.insert(records, { pid = pid, record = record })
    end
  end
  return M.choose(records, procs, agent.pane_id, vim.env.HERDR_SOCKET_PATH)
    or vim.tbl_get(agent, "agent_session", "value")
end

return M
