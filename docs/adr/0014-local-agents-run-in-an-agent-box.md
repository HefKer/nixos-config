# Local agents run in an agent box

Status: accepted

Local agents (Pi today) have no sandbox or permission prompts of their own, and
small local models are easier to inject and more error-prone than Claude, so
they never run loose, not even on the agentspace. Each run is an agent box: a
bubblewrap wrapper, `agent-box`, on any development host, that sees its own
`git clone --local` of the repo read-write, the Nix store read-only, the Nix
daemon socket, and a home of its own per agent; no `~/.ssh`, secrets, gh token,
herdr socket, D-Bus or Wayland; and no network but the model endpoint, unless
`--net` is passed by hand. Claude Code is outside this decision and uses its own
`/sandbox`.

## Considered options

- **A worktree instead of a clone.** Rejected: a worktree's admin files live in
  the main repo's shared git dir, and making that writable lets the agent plant
  hooks that run on the host at the user's next commit, and rewrite any branch.
  From a clone the user fetches the branch out, which runs none of its hooks.
- **A microVM (#190) or Incus container (#67) per run.** Deferred, not
  rejected: worth it once there is a named need, such as Docker inside the box, a
  kernel boundary for untrusted code, or a long-lived agent like Hermes. bwrap
  starts instantly and needs nothing installed.
- **Agents running directly on the agentspace (as #179 first had it).**
  Amended: the agentspace keeps agent load and broken configs away from the
  user's session, but it still holds credentials, so it guards against none of
  reading them, sending data out, or writing outside the task.
