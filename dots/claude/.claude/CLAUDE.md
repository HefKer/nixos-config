To find past Claude Code work, including subagents, run `~/nixos/dots/scripts/session-find <text>` (`--help` for filters) before scanning transcripts by hand.

The `!` prefix has no tty, so `sudo` can't prompt there: give root commands for the user to run in their own terminal, output redirected to a file you then read.

Fence a command the user will paste in a bare ``` with no language tag: a ```` ```fish ```` fence got its tag pasted along and started a nested shell.

On a branch with no upstream, `git log @{u}..` errors instead of listing unpushed commits: check unpushed work with `git log --branches --not --remotes`.

Installed skills in `~/.claude/skills` link into the skillshare source `~/.config/skillshare`, its own git repo: before editing one, read that repo's `AGENTS.md`, which lists the local edits to installed skills.

To move Claude sessions from WezTerm panes into herdr, run `~/nixos/dots/scripts/claude-to-herdr` per pane (its header gives the arguments).

Be extremely concise.  Sacrifice grammar for the sake of concision.

When a message asks more than one thing, the final reply answers each under a short quote of the user's own words (`> …`), including what was already answered mid-turn.

Windows you open to test or screenshot something go to the screen the user isn't on, unfocused, so their typing stays in their own window: run them through `~/nixos/dots/scripts/claude-shot` (`--gui` for a program with its own window, shot in a headless cage), or give the window the app-id `claude-shot-<that output>`, which niri's rules open floating there.
