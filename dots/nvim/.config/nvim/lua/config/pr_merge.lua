-- After a PR merges from Snacks.gh (merge, squash or rebase-merge), the local copy
-- of its base branch catches up with GitHub, so there's no `git pull` to remember.
-- Only for a PR of the repo nvim's cwd is in, and only by fast-forward: a merge
-- commit or a dirty tree in the way leaves the branch alone with a warning.
-- Where the base is checked out (any worktree) it's pulled there; checked out
-- nowhere, `git fetch origin base:base` moves it without a checkout.
-- The PR's branch, if it exists locally, is then deleted, but only when every
-- commit on it is in what GitHub merged (its tip is the PR's head or behind it),
-- and only when no worktree has it checked out.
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

local function update_base(base, wt, cwd)
  local args = wt and { "pull", "--ff-only", "origin", base } or { "fetch", "origin", base .. ":" .. base }
  git(args, wt or cwd, function(done, _, err)
    if done then
      vim.notify(("Local %s updated%s"):format(base, wt and (" in " .. vim.fn.fnamemodify(wt, ":~")) or ""))
    else
      warn(("Local %s not updated: %s"):format(base, err:match("[^\n]*$")))
    end
  end)
end

local function delete_head(head, oid, wt, cwd)
  git({ "rev-parse", "--verify", "--quiet", "refs/heads/" .. head }, cwd, function(exists)
    if not exists then
      return -- never had it locally
    end
    if wt then
      return warn(("Branch %s kept: checked out in %s"):format(head, vim.fn.fnamemodify(wt, ":~")))
    end
    if not oid then
      return warn(("Branch %s kept: the PR's head commit is unknown"):format(head))
    end
    -- Fails too when oid isn't in the local repo: then the branch can't be checked.
    git({ "merge-base", "--is-ancestor", "refs/heads/" .. head, oid }, cwd, function(merged)
      if not merged then
        return warn(("Branch %s kept: it has commits the PR didn't merge"):format(head))
      end
      -- -D, as -d refuses a squashed or rebased branch, whose commits aren't on base.
      git({ "branch", "-D", head }, cwd, function(done, _, err)
        if done then
          vim.notify(("Branch %s deleted"):format(head))
        else
          warn(("Branch %s kept: %s"):format(head, err:match("[^\n]*$")))
        end
      end)
    end)
  end)
end

--- After `pr` ({ repo = "owner/name", base, head?, oid? }) merged: fast-forwards
--- the local base branch and deletes the local head branch, if cwd is in the repo.
function M.sync(pr)
  local cwd = vim.fn.getcwd()
  git({ "remote", "get-url", "origin" }, cwd, function(ok, url)
    if not ok or (M.repo_of(url) or ""):lower() ~= pr.repo:lower() then
      return -- not this repo's PR
    end
    git({ "worktree", "list", "--porcelain" }, cwd, function(_, porcelain)
      update_base(pr.base, M.worktree_of(porcelain, pr.base), cwd)
      if pr.head and pr.head ~= pr.base then
        delete_head(pr.head, pr.oid, M.worktree_of(porcelain, pr.head), cwd)
      end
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
          M.sync({
            repo = item.repo,
            base = item.baseRefName or "main",
            head = item.headRefName,
            oid = item.headRefOid,
          })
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
