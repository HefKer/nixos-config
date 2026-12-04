-- Tests for config.pr_merge, run by the flake check `nvim-prompt-table`:
--   nvim --headless -u NONE -l tests/pr_merge.lua <nvim config dir>
local M = dofile(arg[1] .. "/lua/config/pr_merge.lua")

local failed = 0
local function eq(name, got, want)
	if got ~= want then
		failed = failed + 1
		print(("FAIL %s\n  got:  %s\n  want: %s"):format(name, vim.inspect(got), vim.inspect(want)))
	end
end

eq("ssh remote", M.repo_of("git@github.com:HefKer/nixos-config.git"), "HefKer/nixos-config")
eq("https remote", M.repo_of("https://github.com/HefKer/nixos-config.git"), "HefKer/nixos-config")
eq("https remote, no .git", M.repo_of("https://github.com/HefKer/nixos-config"), "HefKer/nixos-config")
eq("other host", M.repo_of("git@gitlab.com:a/b.git"), nil)

local porcelain = table.concat({
	"worktree /home/u/nixos",
	"HEAD abc",
	"branch refs/heads/main",
	"",
	"worktree /home/u/nixos-wt/feat",
	"HEAD def",
	"branch refs/heads/feat",
	"",
	"worktree /home/u/detached",
	"HEAD 123",
	"detached",
}, "\n")
eq("base in main worktree", M.worktree_of(porcelain, "main"), "/home/u/nixos")
eq("base in another worktree", M.worktree_of(porcelain, "feat"), "/home/u/nixos-wt/feat")
eq("base checked out nowhere", M.worktree_of(porcelain, "dev"), nil)
eq("prefix of a branch isn't it", M.worktree_of(porcelain, "fea"), nil)

-- setup: a merge's success callback, run from a fast event as gh's exit runs it,
-- syncs the PR's base once; other actions don't sync.
local synced = {}
M.sync = function(repo, base)
	vim.fn.getcwd() -- errors in a fast event
	synced[#synced + 1] = repo .. " " .. base
end
local Api = {
	cmd = function(cb)
		local timer = vim.uv.new_timer()
		timer:start(0, 0, function()
			timer:close()
			cb()
		end)
	end,
}
package.loaded["snacks.gh.api"] = Api
package.loaded["snacks.gh.actions"] = {
	_run = function()
		Api.cmd(function() end)
	end,
}
M.setup()
M.setup() -- a config reload runs it again; it must not wrap twice
local run = package.loaded["snacks.gh.actions"]._run
run({ item = { type = "pr", repo = "o/r", baseRefName = "dev" }, opts = { cmd = "merge" } })
run({ item = { type = "pr", repo = "o/r" }, opts = { cmd = "close" } })
vim.wait(1000, function()
	return #synced > 0
end)
vim.wait(50)
eq("merge syncs base once", table.concat(synced, ","), "o/r dev")

if failed > 0 then
	os.exit(1)
end
