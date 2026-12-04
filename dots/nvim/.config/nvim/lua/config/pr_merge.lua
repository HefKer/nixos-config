-- After a PR merges from Snacks.gh (merge, squash or rebase-merge), the local copy
-- of its base branch catches up with GitHub, so there's no `git pull` to remember.
-- Only for a PR of the repo nvim's cwd is in, and only by fast-forward: a merge
-- commit or a dirty tree in the way leaves the branch alone with a warning.
-- Where the base is checked out (any worktree) it's pulled there; checked out
-- nowhere, `git fetch origin base:base` moves it without a checkout.
local M = {}

--- "owner/name" from a GitHub remote URL (ssh or https), or nil.
function M.repo_of(url)
  local path = url:match("github%.com[:/](.+)$")
  return path and path:gsub("%.git$", ""):gsub("/$", "") or nil
end

--- The worktree that has `branch` checked out, from `git worktree list --porcelain`.
function M.worktree_of(porcelain, branch)
  local path
  for line in (porcelain .. "\n"):gmatch("(.-)\n") do
    path = line:match("^worktree (.+)$") or path
    if line == "branch refs/heads/" .. branch then
      return path
    end
  end
end

local function git(args, cwd, cb)
  vim.system(vim.list_extend({ "git" }, args), { cwd = cwd, text = true }, function(out)
    vim.schedule(function()
      cb(out.code == 0, vim.trim(out.stdout or ""), vim.trim(out.stderr or ""))
    end)
  end)
end

local function warn(msg)
  vim.notify(msg, vim.log.levels.WARN, { title = "PR merge" })
end

--- Fast-forwards the local `base` branch of `repo` ("owner/name") if cwd is in it.
function M.sync(repo, base)
  local cwd = vim.fn.getcwd()
  git({ "remote", "get-url", "origin" }, cwd, function(ok, url)
    if not ok or (M.repo_of(url) or ""):lower() ~= repo:lower() then
      return -- not this repo's PR
    end
    git({ "worktree", "list", "--porcelain" }, cwd, function(_, porcelain)
      local wt = M.worktree_of(porcelain, base)
      local args = wt and { "pull", "--ff-only", "origin", base } or { "fetch", "origin", base .. ":" .. base }
      git(args, wt or cwd, function(done, _, err)
        if done then
          vim.notify(("Local %s updated%s"):format(base, wt and (" in " .. vim.fn.fnamemodify(wt, ":~")) or ""))
        else
          warn(("Local %s not updated: %s"):format(base, err:match("[^\n]*$")))
        end
      end)
    end)
  end)
end

-- Snacks.gh has no after-merge hook: its runner (actions._run) hands Api.cmd a
-- callback it calls only on success, synchronously within _run, so Api.cmd is
-- wrapped for the length of a merge's _run to add sync to that callback.
function M.setup()
  local Actions = require("snacks.gh.actions")
  local Api = require("snacks.gh.api")
  local run = Actions._pr_merge_orig or Actions._run
  Actions._pr_merge_orig = run
  Actions._run = function(ctx, force)
    local item = ctx.item
    if ctx.opts.cmd ~= "merge" or item.type ~= "pr" or not item.repo then
      return run(ctx, force)
    end
    local cmd = Api.cmd
    Api.cmd = function(cb, opts)
      return cmd(function(...)
        cb(...)
        -- The callback runs in a fast event (gh's exit), where vim.fn is off limits.
        vim.schedule(function()
          M.sync(item.repo, item.baseRefName or "main")
        end)
      end, opts)
    end
    local ok, err = pcall(run, ctx, force)
    Api.cmd = cmd
    if not ok then
      error(err, 0)
    end
  end
end

return M
