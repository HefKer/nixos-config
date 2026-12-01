# Names of the nixos repo's linked worktrees, which sit under
# ~/nixos/.claude/worktrees/, read from git so a new one needs no config edit.
# Skips the main checkout and worktrees elsewhere (scratch checkouts under /tmp).
function __nixos_worktrees
    set -l dir ~/nixos/.claude/worktrees
    git -C ~/nixos worktree list --porcelain 2>/dev/null \
        | string replace -rf '^worktree '(string escape --style=regex -- $dir)'/([^/]+)$' '$1'
end
