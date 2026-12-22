# herdr

[herdr](https://herdr.dev) is a terminal multiplexer built around coding agents.
It's where my Claude Code sessions, shells and editors live. Only
[`config.toml`](.config/herdr/config.toml) is linked, because
`~/.config/herdr/` also holds herdr's runtime state.

## Worth stealing

- <a id="prompt-pane"></a>**`prefix+a`: a full-screen Neovim prompt pane over Claude.**
  It opens a zoomed nvim buffer holding Claude's unsent prompt, and
  sends it back when you're done. Once open, `prefix+a` from Claude goes back
  to it, and from the prompt pane restarts its nvim, draft kept, to load config
  changes. See the
  [nvim README](../nvim/README.md#prompt-pane) for the editor side.
- <a id="new-claude-tab"></a>**`ctrl+alt+t`: a new tab with a fresh Claude, the
  prompt pane already open over it.** An fzf menu in the new tab picks the model
  first (fable, opus, sonnet, haiku, or your default), so it works over SSH too;
  Escape closes the tab. Its last entry, `resume a session`, opens the prompt
  pane's [sessions picker](../nvim/README.md#stash) there instead. In the focused pane's directory, with the
  cursor in an empty draft. The tab lands in the space for that directory's
  repo (`dots`) or linked worktree (`nixos/<slug>`), in the session you're in,
  made if missing; outside any repo, in one `misc` space per session. If
  Claude doesn't start within 10s, the tab is left on its pane with a
  notification. `prefix+alt+t` too. A resumed session gets its tab the same way,
  in its own directory's space.
  [`scripts/claude-prompt-tab`](../scripts/claude-prompt-tab)
- <a id="account-switch"></a>**`prefix+u`: move the focused Claude session to
  your other account.** It exits an idle Claude and resumes the same session in
  the same pane under the other account, through the fish
  [`csend`](../fish/README.md#csend). For when one account's weekly limit runs out.
  An unsent prompt comes along, and a session with nothing sent yet starts afresh
  on the other account.
  It works from the [prompt pane](#prompt-pane) too, which keeps its draft, and
  shows a `hulio` badge in place of the statusline it covers.
  [`scripts/herdr-claude-account`](../scripts/herdr-claude-account)
- <a id="claude-to-herdr"></a>**WezTerm's `Alt+M`: move a Claude session from
  a plain WezTerm pane into herdr.** For a conversation started outside herdr that
  grew big. It exits the idle Claude, closes the WezTerm pane, and resumes the
  session in a new herdr tab in the space for its directory, with the
  [prompt pane](#prompt-pane) open and the unsent prompt in it. It goes to the
  herdr session a WezTerm tab is showing, and focuses that tab. With several
  shown, or none, WezTerm asks which; with none, it opens a WezTerm window on
  the one picked.
  [`scripts/claude-to-herdr`](../scripts/claude-to-herdr),
  [`keys.lua`](../wezterm/.config/wezterm/keys.lua) (`claude_to_herdr`)
- <a id="review"></a>**`prefix+d`: review the agent's diff and comment back.**
  This opens [herdr-hunk-diff](https://github.com/jhochenbaum/herdr-hunk-diff)'s
  review pane, which refreshes as files change. `prefix+shift+s` sends the inline
  comments to the agent. Staged, branch and commit variants are on
  `prefix+shift+a/b/c`.
  [c230f5d](https://github.com/HefKer/dots/commit/c230f5d),
  [da30fe1](https://github.com/HefKer/dots/commit/da30fe1)
- <a id="smart-splits"></a>**`Ctrl+h/j/k/l` moves between herdr panes and nvim
  splits as one.** When nvim is the pane's foreground program, the keys go to
  nvim. At an edge with no neighbour, the pane gets the key, so `Ctrl+l` still
  clears a shell.
  [094dc2b](https://github.com/HefKer/dots/commit/094dc2b)
- <a id="tools"></a>**One-key tools.** `prefix+g` opens lazygit, `prefix+y`
  yazi, and `prefix+f` a floating shell, each through a herdr plugin.
- <a id="nav"></a>**Agent navigation.** `ctrl+alt+j/k` cycles through agents,
  `ctrl+alt+1..9` jumps to the agent at that position in the sidebar, and
  `ctrl+alt+a` walks the agents waiting on you: blocked on a question or
  approval, then finished unseen, then idle, each newest first, while its prompt
  cache is warm. Repeated presses skip agents already visited. Each lands on the tab's
  [prompt pane](#prompt-pane) instead of Claude when it has one (`prefix+alt+…`
  works too). Each agent's sidebar entry shows its context in tokens as `$ctx`,
  reported by the Claude statusline, and
  [`herdr-auto-title`](.config/herdr-auto-title/config.env) names tabs after their
  agent, not the prompt pane over it.
  [`scripts/herdr-agent-cycle`](../scripts/herdr-agent-cycle),
  [4a2ee88](https://github.com/HefKer/dots/commit/4a2ee88),
  [e9f7f12](https://github.com/HefKer/dots/commit/e9f7f12)
- <a id="agent-focus"></a>**`prefix+v`: keep agent navigation in this space.**
  The [agent-focus plugin](plugins/agent-focus/herdr-plugin.toml) narrows the
  agent sidebar, and with it `ctrl+alt+j/k` and `1..9`, to the current space's
  agents, plus any agent elsewhere that is blocked or finished unseen. The choice
  survives a server restart. The flake registers it in place from this
  repo, so edits need no rebuild.
  [`agent-focus.py`](plugins/agent-focus/agent-focus.py)
- <a id="agent-notify"></a>**Clickable notifications for blocked agents.**
  herdr's `system` toasts run a plain `notify-send` that ignores clicks. The
  [agent-notify plugin](plugins/agent-notify/herdr-plugin.toml) sends its own
  notification when an agent you aren't looking at (in its own pane or its tab's
  prompt pane) blocks. Clicking it
  switches wezterm to the tab running herdr, raises that window in niri, and opens
  the agent in its own pane, since a question or a permission prompt is answered
  there, not in nvim. A newer status for the same pane replaces the old notification.
  A finished agent pops nothing up: it joins the [attention
  queue](https://github.com/HefKer/nixos-config#attention), whose `Mod+Shift+N`
  opens it through the same `go`, a finished Claude in its [prompt pane](#prompt-pane),
  reusing one already open.
  [`agent-notify.py`](plugins/agent-notify/agent-notify.py)
- <a id="resurrect"></a>**A reboot costs nothing.** herdr brings panes back as
  bare shells; [herdr-resurrect](https://github.com/ntindle/herdr-resurrect)
  snapshots what each one runs and, on the first attach after the server
  starts, once herdr's own `resume_agents_on_restore` has resumed Claude,
  relaunches it: nvim with its directory's session loaded, a prompt pane zoomed
  over its tab's Claude with the saved draft (closed if the tab has no one
  Claude), and the other programs on an explicit allowlist. Each goes back
  into the pane it ran in, found by tab number and pane id: a pane or tab
  closed since the snapshot stays closed, and a pane already running something,
  even a program `exec`ed over its shell, is left alone. Stopped sessions
  stay stopped until attached. Snapshots follow pane and workspace events, the
  last one in a burst too; for a timed one, open its `resurrect autosave` pane
  and leave it running.
  [`allowlist.txt`](.config/herdr/plugins/config/ntindle.herdr-resurrect/allowlist.txt),
  [`settings.json`](.config/herdr/plugins/config/ntindle.herdr-resurrect/settings.json),
  [`scripts/claude-prompt`](../scripts/claude-prompt),
  [`pkgs/herdr-resurrect`](../../pkgs/herdr-resurrect/default.nix)
- <a id="reload-all"></a>**`HRL`: reload the config in every running session.**
  Each named session runs its own server, and a bare `herdr server
  reload-config` reaches only `default`. This reloads each running one, leaves
  stopped ones stopped, and prints a line per session: `ok`, or the diagnostics
  the reload reported, which catch the invalid values `herdr config check`
  misses. Non-zero exit if any did.
  [`scripts/herdr-reload`](../scripts/herdr-reload)
- <a id="scratch-server"></a>**`herdr-scratch`: a throwaway server, safe from
  inside herdr.** A pane's `HERDR_SOCKET_PATH` beats `HERDR_SESSION`, so a test
  server command run from one hits the live server, and a `herdr server stop`
  kills it. This starts a server in a fresh temp dir with every herdr variable
  cleared, a copy of your config (or `--config FILE`, e.g. an unlinked edit),
  runs your command against it (`herdr-scratch herdr` attaches), then stops it
  and deletes its files.
  [`scripts/herdr-scratch`](../scripts/herdr-scratch)

The prefix is `Ctrl+Space`.
