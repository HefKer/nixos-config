# niri

[niri](https://github.com/YaLTeR/niri) is a scrolling Wayland compositor.
`config.kdl` is niri's default config, with DankMaterialShell's binds and
look included from the files it generates under `dms/`. Each host's layout,
workspaces and touchpad live in `host/<host>.kdl`, which the nixos flake links
to `~/.config/niri-host.kdl`.

## Worth stealing

- <a id="dim-unfocused"></a>**Every window but the focused one fades.** One
  window rule sets unfocused windows to 80% opacity, on every screen, so focus
  shows at a glance while the focus ring stays slim. Floating windows stay
  opaque, so a floating call window stays readable.
  [`config.kdl`](.config/niri/config.kdl)
- <a id="cast-target-border"></a>**The window you're sharing turns red.** One
  window rule gives the target of a window cast, the Dynamic Cast Target
  included, a red border and focus ring, so a glance says what the meeting
  sees. Whole-monitor casts aren't marked.
  [`config.kdl`](.config/niri/config.kdl)
- <a id="fixed-workspaces-second-screen"></a>**Numbered workspaces that stay
  put on both screens.** Named workspaces persist when empty, so Mod+3 reaches
  workspace 3 without filling 1 and 2 first. Names are global, so the second
  screen's are prefixed, and Mod+N goes by position.
  [`desktop.kdl`](host/desktop.kdl)
- <a id="vertical-full-width"></a>**Full-width windows on the vertical screen
  only.** A `layout` block on each named workspace pinned to that screen sets
  its default column width, in a file DankMaterialShell's generated outputs
  config can't overwrite.
  [`desktop.kdl`](host/desktop.kdl)
- <a id="quick-run"></a>**Run a command from anywhere, and background it.**
  Mod+; opens a small floating fish prompt in vi normal mode, the clipboard a
  `p` away, unrun until Enter. The output stays until a key, and a failure or a
  run over 10 s sends a notification. Mod+; while it runs hides it on a spare
  workspace (niri has no minimize) and again brings it to the workspace you're
  on; a hidden run that succeeds closes itself and says so, and one that fails
  notifies with a Show button. Long, rare commands are kept as saved
  commands: `s` on the closing screen names the one just run, and `s` in normal
  mode picks one through fzf onto the command line, unrun, to edit first
  (Ctrl+D in the picker deletes one).
  [`quick-run`](../scripts/quick-run)
- <a id="scratch"></a>**Toggle an app like a scratchpad.**
  Mod+Alt+N opens nvim in the notes vault, its last session restored; again
  while it's focused hides it on a spare workspace, and again brings it to the
  workspace you're on. Any app-id works: `scratch APP-ID CMD...`.
  [`scratch`](../scripts/scratch)
- <a id="workspace-merge"></a>**Merge a whole workspace into any other.**
  Mod+Shift+Ctrl+P lists every workspace on every monitor in fuzzel, with its
  window count, and moves all the focused workspace's windows into the pick.
  Columns move whole and in order, so stacked windows stay stacked, and it
  works across monitors although niri's workspace indices are per-monitor.
  [`workspace-merge`](../scripts/workspace-merge)
- <a id="game-mod-menu"></a>**A popup of mod actions over a fullscreen game.**
  Caps+Space in Palworld opens a wlr-which-key menu that names the rare actions
  of its mods, and a letter presses that mod's own combo in the game, so only
  one key has to be remembered. kanata sends the menu's key only in that game's
  layer. The combo goes out once the game has the focus again, through dotool's
  daemon with each key held 30 ms, since mods that poll the keyboard miss an
  instant press.
  [`palworld.yaml`](../wlr-which-key/.config/wlr-which-key/palworld.yaml) ·
  [`game-send`](../scripts/game-send)
