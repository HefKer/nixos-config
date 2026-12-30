# dots

My Linux desktop: [niri] + [DankMaterialShell] on NixOS, themed Everforest,
and driven from the keyboard wherever possible: [qutebrowser], [WezTerm],
[Neovim], [herdr] and [kanata].

[niri]: https://github.com/YaLTeR/niri
[DankMaterialShell]: https://github.com/AvengeMedia/DankMaterialShell
[qutebrowser]: qutebrowser/
[WezTerm]: wezterm/
[Neovim]: nvim/
[herdr]: herdr/
[kanata]: kanata/

![qutebrowser with icon-only tabs on the left](qutebrowser/screenshots/overview.png)

Feel free to take whatever's useful. Most packages have a README with a
**Worth stealing** list: each entry is one feature, linked to the file it lives in
and the commit that added it. The commit message says why it's built that way.
System-level pieces, like the kanata services and misfire tests, dotfile
link checks and herdr plugin packaging, are in the [flake's Worth
stealing list][nixos-worth-stealing].

[nixos-worth-stealing]: ../README.md#worth-stealing

## Highlights

- **qutebrowser:** [sessions you can park tabs in and pull them back out
  of][session-append], [YouTube ad blocking that works][youtube-adblock],
  [hint-driven focus for scrollable areas and hidden file
  inputs][scrollable-hints], and [fixes for printing][printing] and [dead hints
  after cross-site navigation][injectfix]
- **WezTerm:** [quick select that copies URLs without the trailing
  punctuation][quick-select-prose], and copies [inline
  code][claude-inline-code] and [whole code blocks][claude-code-blocks] out of
  Claude Code
- **Neovim + herdr:** [a prompt pane for writing to Claude Code in
  Neovim][prompt-pane], and [diff review with comments sent back to the
  agent][review]
- **kanata:** [home-row mods that don't misfire on fast rolls][home-row-mods],
  with [regression tests][tests]
- **fish:** [`nixup`][nixup] and [`nixlog`][nixlog] for checking nixpkgs
  updates before a rebuild, and [`cmv`][cmv] for moving a project without
  losing its Claude Code sessions

[session-append]: qutebrowser/README.md#session-append
[youtube-adblock]: qutebrowser/README.md#youtube-adblock
[scrollable-hints]: qutebrowser/README.md#scrollable-hints
[printing]: qutebrowser/README.md#printing
[injectfix]: qutebrowser/README.md#injectfix
[quick-select-prose]: wezterm/README.md#quick-select-prose
[claude-inline-code]: wezterm/README.md#claude-inline-code
[claude-code-blocks]: wezterm/README.md#claude-code-blocks
[prompt-pane]: nvim/README.md#prompt-pane
[review]: herdr/README.md#review
[home-row-mods]: kanata/README.md#home-row-mods
[tests]: kanata/README.md#tests
[nixup]: fish/README.md#nixup
[nixlog]: fish/README.md#nixlog
[cmv]: fish/README.md#cmv

## Packages

| Package | What it is | |
|---|---|---|
| [qutebrowser](qutebrowser/) | Keyboard-driven browser, with userscripts and greasemonkey scripts | [README](qutebrowser/README.md) |
| [wezterm](wezterm/) | Terminal, built around quick select | [README](wezterm/README.md) |
| [nvim](nvim/) | LazyVim, plus the Claude Code prompt pane | [README](nvim/README.md) |
| [herdr](herdr/) | Terminal multiplexer for coding agents | [README](herdr/README.md) |
| [yazi](yazi/) | Terminal file manager: herdr and WezTerm openers, git status, vim counts | [README](yazi/README.md) |
| [fish](fish/) | Shell: vi keys, fzf, NixOS and Claude Code helpers | [README](fish/README.md) |
| [kanata](kanata/) | Keyboard remapper: home-row mods, layers, tests | [README](kanata/README.md) |
| [niri](niri/) | Scrolling Wayland compositor, split into one file per topic under `dms/` | [README](niri/README.md) |
| [DankMaterialShell](DankMaterialShell/) | Bar, launcher and theming for niri; generates the colour schemes the others read; Claude usage limits in the bar | [README](DankMaterialShell/README.md) |
| [starship](starship/) | Prompt, from the commented defaults | |
| [fastfetch](fastfetch/) | System info in Everforest, with icon keys in a frame | [screenshot](fastfetch/screenshots/fastfetch.png) |
| [btop](btop/) | Resource monitor, Everforest soft | |
| [atuin](atuin/) | Shell history search | |
| [tmodloader](tmodloader/) | Terraria mod packs (visuals, QOL, and standalone content playthroughs) downloaded and built from a list of workshop IDs | [README](tmodloader/README.md) |
| [tealdeer](tealdeer/) | tldr pages, refreshing themselves; fish's Alt+T shows one for the command being typed | |
| [pi](pi/) | Coding agent for local models: its provider entry for the desktop's llama-swap | |
| [bind-palette](bind-palette/) | Rows the bind palette (`s k` on the desktop leader) hides: Alt+H in it hides a row, Alt+Shift+H shows the hidden ones; `~regex` lines hide whole families | |
| [go-palette](go-palette/) | The Go palette's one-offs and project agents, listed in the shell launcher before qutebrowser's quickmarks and search engines | |
| [backlog](backlog/) | Projects the `backlog` quick capture (Mod+B) files ideas into, one GitHub tracker each | |
| [fuzzel](fuzzel/) | App launcher and picker for the qutebrowser session scripts | |
| [marksman](marksman/) | Markdown language server for nvim: notes named by file name, as Obsidian does, so `[[links]]` stay unambiguous | |
| [hunk](hunk/) | Diff viewer used for reviewing agent changes | |
| [mgba](mgba/) | GBA/GB emulator: integer scaling, interframe blending, GBA colour shader, rewind, 3× fast-forward, state saved on exit | |
| [mpv](mpv/) | Video player: uosc in Everforest, YouTube capped at 1080p and quick to start, thumbnails, AniList sync | [README](mpv/README.md) |
| [yt-dlp](yt-dlp/) | Video downloader: no AV1, metadata on; [`scripts/ytdl`](scripts/ytdl) wraps it with subtitles for qutebrowser's `emd` binds | |
| [lazygit](lazygit/) | Git TUI in the DMS accent: detailed graph, flat file list, g/G, edit in a herdr split | [README](lazygit/README.md) |
| [vesktop](vesktop/) | Discord client: Vesktop and Vencord settings and Quick CSS; the theme comes from DankMaterialShell | [README](vesktop/README.md) |
| [voxtype](voxtype/) | Local dictation: Whisper small.en, toggled by Mod+' (Mod+Shift+' discards), typed through a long-lived dotoold; a vocabulary prompt and spoken-term fixes for NixOS words, a local-model pass for misheard common words, fed by a 30-day log of raw dictations; Mod+Ctrl+' runs a spoken command from `commands.toml` instead | |
| [wlr-which-key](wlr-which-key/) | The desktop leader (Mod+Ctrl+Space): a hint popup of rare desktop actions and app IPC actions, in LazyVim's groups; the bind palette (`s k`) searches it. `palworld.yaml` is a game's [mod menu](niri/README.md#game-mod-menu) | |
| [xdg](xdg/) | Default apps for file types and link schemes | [README](xdg/README.md) |
| [xdg-desktop-portal-termfilechooser](xdg-desktop-portal-termfilechooser/) | File picker portal: apps that use it get yazi in WezTerm | |
| [claude](claude/) | Claude Code: global `CLAUDE.md`, keybindings, statusline, hooks and the launch guard, and session colours, an open steps list and `/keep` for the desktop app; `settings.json` stays in `~/.claude`, since Claude Code rewrites it | [README](claude/README.md) |
| [scripts](scripts/) | Helpers the configs call (prompt pane, qutebrowser sandbox, unfocused screenshots, [`quick-run`](scripts/quick-run) behind Mod+;, [`scratch`](scripts/scratch) behind Mod+Alt+N, [`claude-duet`](scripts/claude-duet) behind Mod+Alt+C, [`claude-duet-voice`](scripts/claude-duet-voice) behind Mod+T, [`bar-toggle`](scripts/bar-toggle) behind the desktop leader's bar entry, [`game-send`](scripts/game-send) behind the Palworld popup's, [`workspace-merge`](scripts/workspace-merge) behind Mod+Shift+Ctrl+P); [`nvim-reload`](scripts/nvim-reload) reloads nvim's `lua/config/` in every running nvim, [`herdr-reload`](scripts/herdr-reload) herdr's config in every running session, and [`herdr-scratch`](scripts/herdr-scratch) runs a command against a throwaway herdr server; [`jev`](scripts/jev) asks TypeSafe's decision model a yes/no, choice or rubric question from the shell, or where something is in an image (`jev box`); `jev ask --image` sends any request with images; [`proxy-why`](scripts/proxy-why) tells whether a site that failed through Proton is blocked on the exit, and [`proxy-watch`](scripts/proxy-watch) runs it on Privoxy's failures | |

Each package mirrors where its files go under `$HOME`, so
`qutebrowser/.config/qutebrowser/` is `~/.config/qutebrowser/`. To borrow a
config, copy that directory or just the file you want. Colours generally come
from DankMaterialShell, so swap in your own scheme where a README mentions
`dank-theme`.

## How this directory is wired

The rest is for me and for agents working here: how these files reach
`$HOME` on my machines. This directory holds the files; it does not place them.
Home-manager, in [the flake around it](../README.md), wires them in. This directory is the
**dotfiles root**.

### Layout

Each top-level dir is one application's package. Its tree mirrors where the
files appear under `$HOME`:

```
<pkg>/.config/<app>/...   →   ~/.config/<app>/...
```

Which paths are actually linked is the **link set**, declared in
[`homes/modules/dotfiles.nix`][dotfiles.nix]: a shared layer every host gets,
plus a per-host layer on top. A file here that no entry names is not linked
anywhere; adding a package means adding an entry there and rebuilding once.

[dotfiles.nix]: ../homes/modules/dotfiles.nix

The links are **out-of-store symlinks**: `~/.config/<app>` resolves to this
directory, not to a copy in the Nix store. Editing a file here takes effect
immediately, with no rebuild, and applications that rewrite their own config
keep working. That is deliberate — store copies were considered and rejected
for machines I sit at, so don't "fix" it. See [ADR-0001]
for the reasoning and the [glossary] for the terms.

[ADR-0001]: ../docs/adr/0001-dotfiles-wired-by-home-manager-as-out-of-store-symlinks.md
[glossary]: ../GLOSSARY.md

#### Bootstrapping a new machine

This directory is the dotfiles root at `~/nixos/dots`, so it is there once
the repo is cloned or synced to `~/nixos`; the order is in the repo's README.
Nix cannot verify where the checkout is: until it is there, every link
dangles silently, and the applications fail obscurely (defaults, or errors
reading their config) rather than loudly.

### What's linked where

| Pkg | App | Linked | Notes |
|-----|-----|--------|-------|
| [`fish`](fish/) | fish shell | `~/.config/fish/` | Vi keys, zoxide-shadowed `cd`, FZF widgets, `yt_chat` / `yt_summarize` for YouTube transcripts, `ask_local` for the local models. |
| [`niri`](niri/) | [niri](https://github.com/YaLTeR/niri) Wayland compositor | `~/.config/niri/`, plus `~/.config/niri-host.kdl` | `config.kdl` `include`s split files under `dms/` (binds, outputs, windowrules, …). Driven by DMS. Each host gets its own `host/<host>.kdl` (layout, touchpad) at the canonical name `niri-host.kdl`. |
| [`DankMaterialShell`](DankMaterialShell/) | [DMS](https://github.com/AvengeMedia/DankMaterialShell) niri shell | `~/.config/DankMaterialShell/` (the nvim colorscheme reads it via DMS's own `~/.config/dms` symlink) | Settings, themes, plugin metadata. |
| [`nvim`](nvim/) | Neovim | `~/.config/nvim/` | [LazyVim](https://www.lazyvim.org/) base. User plugins in `lua/plugins/`, config in `lua/config/`. |
| [`wezterm`](wezterm/) | [WezTerm](https://wezterm.org/) | `~/.config/wezterm/` | `wezterm.lua` loads `keys.lua` and sets `color_scheme = "dank-theme"` from `colors/dank-theme.toml`. |
| [`herdr`](herdr/) | [herdr](https://herdr.dev) agent multiplexer | `config.toml`, the hunk-diff and herdr-resurrect plugin configs, and `~/.config/herdr-auto-title/config.env` | See note below; auto-title's directory also holds its state, so only `config.env` is linked. |
| [`git`](git/) | git | `config`, `ignore` and `allowed_signers` only | The directory takes git's runtime state (credential store, gitk), so the three files are linked alone. |
| [`qutebrowser`](qutebrowser/) | [qutebrowser](https://qutebrowser.org/) | `~/.config/qutebrowser/`, plus `userscripts/` | Multi-file config split across `appearance`, `privacy`, `filepicker`, `binds`, `search_engines`. Themes under `themes/`. Only `userscripts/` is linked under `~/.local/share/qutebrowser`, whose history and caches stay out of here. See deps below. |
| [`mgba`](mgba/) | [mGBA](https://mgba.io/) | `config.ini` only | The directory also holds the game library databases and `qt.ini`; mGBA writes `config.ini` in place, so the file link survives. It also records window size and last folder. |
| [`mpv`](mpv/) | [mpv](https://mpv.io/) | `~/.config/mpv/` | `mpv.conf`, `input.conf`, and `script-opts/` for the scripts the flake installs. |

Directories are linked whole unless they hold runtime state, because an
application that saves by writing a temp file and renaming it over the target
destroys a file-level link.

> [!NOTE]
> `~/.config/herdr/` is also herdr's runtime state dir (`*.sock`, `session.json`, logs), so only `config.toml` is linked rather than the whole directory.

#### Unlinked dirs

- [`kanata/`](kanata/) — The [kanata](https://github.com/jtroo/kanata) keymap shared by every keyboard. Not in the link set: the flake's kanata services read `keymap.kbd` straight from here through a read-only bind, and each instance's `defcfg` (devices, TCP port) is generated there and `include`s this file. Edit it, then press Fn2+`\` (`lrld`) to live-reload. `keymap-drawer.yaml` gives the keymap viewer (Mod+/) legends for the aliases its parser can't read; the viewer redraws on every save.
- [`wallpapers/`](wallpapers/) — Wallpapers, stored as lossless JPEG XL in Git LFS (needs `git-lfs`; `../.githooks/pre-push` uploads them). DMS points at them directly via its saved `wallpaperPath`, so nothing links them.
- `proxy/` — Gitignored, so not in the public repo: `direct.txt`, the sites Privoxy sends direct rather than through Proton, read by `~/nixos/homes/modules/privoxy.nix`.
- [`../.githooks/`](../.githooks/) — Pre-commit syntax/format checks for staged configs (stylua, `fish -n`, `niri validate`, …) and a Packages row for every package; post-commit reloads nvim's `lua/config/` and herdr's config in running apps; post-commit and post-merge build the system in the background. Enable once per clone with `git config core.hooksPath .githooks`.

### Application-written state

Config directories are linked whole, so anything an application writes at
runtime lands here too. That is contained with ignore rules rather than by
linking individual files:

- **git** — `.gitignore`, so `git status` reports only what is authored here.
- **Syncthing** — the `nixos` row's excludes in the flake's
  [`homes/modules/syncthing/table.nix`][syncthing-table], so each host keeps its
  own copy instead of receiving the other's. A rule there takes a rebuild.

[syncthing-table]: ../homes/modules/syncthing/table.nix

Both lists must stay in step. The load-bearing case is
`niri/.config/niri/dms/outputs.kdl`: DMS regenerates it from the compositor's
live outputs, so syncing it hands the laptop the desktop's monitor layout.

### Screenshots

A package's screenshots live in `<pkg>/screenshots/`, next to its README, named
for what they show (`hints.png`). Package roots are never linked, so the images
stay out of `$HOME`.

Every image is public for good, since LFS objects outlive a deleted file. So
each one comes from a **throwaway instance** that has the repo's config and none
of my data:

- **qutebrowser**: [`scripts/qute-sandbox`][qute-sandbox], which runs it in a
  headless cage and captures it with `shot`, or `--basedir` on
  a short path holding a copy of the config. The IPC socket lives under the
  basedir, and a long path overflows the socket path limit.
- **Terminal apps**: [`scripts/claude-shot`][claude-shot] opens the program in
  a new WezTerm window on the screen I'm not using, without taking focus, and
  captures only that window, so nothing else on screen is in the image.
- **GUI apps**: `claude-shot --gui` runs the program in a headless
  [cage](https://github.com/cage-kiosk/cage), which never appears on a screen.

[qute-sandbox]: scripts/qute-sandbox
[claude-shot]: scripts/claude-shot

The DMS bar (notifications, media, window titles), atuin, btop and herdr's
sidebar show live personal data, so I take those myself. I look at every image
before it's committed.
