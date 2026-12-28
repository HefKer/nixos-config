# fish

My [fish](https://fishshell.com/) config: vi keys, fzf widgets, a
[starship](../starship/) prompt, and a set of functions for NixOS and Claude Code.

![fish with starship and fastfetch](../fastfetch/screenshots/fastfetch.png)

[`config.fish`](.config/fish/config.fish) is only an index. The config lives in
[`conf.d/`](.config/fish/conf.d/), one file per topic, loaded in filename order:

| File | What it holds |
|---|---|
| [`00-env.fish`](.config/fish/conf.d/00-env.fish) | Exported variables, `PATH`, vi key mode |
| [`10-tools.fish`](.config/fish/conf.d/10-tools.fish) | atuin |
| [`20-fzf.fish`](.config/fish/conf.d/20-fzf.fish) | fzf defaults and widgets (`Ctrl+F` files, `Ctrl+G` dirs) |
| [`25-help.fish`](.config/fish/conf.d/25-help.fish) | `Alt+T`: tldr page for the command being typed |
| [`30-alias.fish`](.config/fish/conf.d/30-alias.fish) | Aliases |
| [`40-abbr.fish`](.config/fish/conf.d/40-abbr.fish) | Abbreviations |
| [`50-hooks.fish`](.config/fish/conf.d/50-hooks.fish) | Event handlers |

Commands are autoloaded from [`functions/`](.config/fish/functions/), one per file.

## Worth stealing

### NixOS

- <a id="nixup"></a>**`nixup`: check for a newer version before rebuilding.**
  Compares an installed package, or all of them, against a nixpkgs channel, so
  you know what a rebuild would actually update.
  [`nixup.fish`](.config/fish/functions/nixup.fish) ·
  [5af88ff](https://github.com/HefKer/dots/commit/5af88ff),
  [05b00d2](https://github.com/HefKer/dots/commit/05b00d2)
- <a id="nixlog"></a>**`nixlog`: a package's upstream changelog.** Pulls the
  changelog or release notes for a nixpkgs package at a given version out of its
  source. [`nixlog.fish`](.config/fish/functions/nixlog.fish) ·
  [42088d8](https://github.com/HefKer/dots/commit/42088d8)
- <a id="nrs"></a>**`nrs` / `nrb`: rebuild from any worktree** of the
  NixOS flake. Builds the worktree you're standing in, else the main checkout, or the one
  named (`nrs smart-shot`, `#host` suffix allowed), with names tab-completed from
  `git worktree list`. Prints the command first; extra args reach `nixos-rebuild`.
  Asks for the sudo password at once, then evaluates and builds as you, with
  root only for activation, so it can use what [prebuild](../../README.md#prebuild) cached.
  [`__nixos_rebuild.fish`](.config/fish/functions/__nixos_rebuild.fish)
- <a id="nixfind"></a>**`nixfind`: one fuzzy search over packages and options.**
  fzf over [nix-search-tv](https://github.com/3timeslazy/nix-search-tv)'s index of
  nixpkgs, NUR, NixOS and Home Manager options, with docs in the preview; Enter
  prints the bare name, so `nix shell nixpkgs#(nixfind rg)` works.
  [`nixfind.fish`](.config/fish/functions/nixfind.fish)
- <a id="mkp"></a>**`mkp <template> <name>`: start a project from a flake
  template.** Makes `~/dev/<name>`, runs `nix flake init -t` with the template,
  `git init`, `direnv allow` and `zoxide add`, and leaves you in it. The
  template names are read from the flake, so a new template needs no edit here;
  they tab-complete. Refuses an existing directory or unknown template, naming
  the valid ones. [`mkp.fish`](.config/fish/functions/mkp.fish)
- <a id="hmopt"></a>**`hmopt`: search Home Manager options offline**, from the
  Nix store. [`hmopt.fish`](.config/fish/functions/hmopt.fish)

### Git

- <a id="hb"></a>**`hb`: review a branch in [hunk](https://github.com/modem-dev/hunk).**
  Pick a branch in fzf, most recently committed first, and review it against
  `main` from its merge-base, so only the branch's own commits show.
  [`hb.fish`](.config/fish/functions/hb.fish) ·
  [0ab1fe7](https://github.com/HefKer/dots/commit/0ab1fe7)

### Claude Code

- <a id="cmv"></a>**`cmv`: move a project without losing its Claude sessions.**
  Claude Code files sessions by directory, so a plain `mv` strands them. `cmv`
  moves the sessions along, so `--resume` still finds them.
  [`cmv.fish`](.config/fish/functions/cmv.fish) ·
  [4b62e61](https://github.com/HefKer/dots/commit/4b62e61)
- <a id="csend"></a>**`csend`: move a Claude session to your other account.**
  Sessions are files under each account's config dir, and nothing server-side
  ties one to an account, so `csend <id>` moves them between `~/.claude` and
  `~/.claude-hulio` and `-r` resumes it there; `-r` on a session with nothing
  sent yet, which has no transcript, starts a new one there. `claude-hulio` (`CH`) starts the
  second account.
  [`csend.fish`](.config/fish/functions/csend.fish),
  [`claude-hulio.fish`](.config/fish/functions/claude-hulio.fish)
- <a id="agents-slice"></a>**Claude and `lowpri` jobs yield to the desktop.**
  `claude` starts every session as a scope in a low-weight `agents.slice`, and
  `lowpri <cmd>` puts your own heavy jobs there too, so neither stalls the apps
  you're using. The slice itself is in the [NixOS
  config](https://github.com/HefKer/nixos-config#agents-slice).
  [`claude.fish`](.config/fish/functions/claude.fish),
  [`lowpri.fish`](.config/fish/functions/lowpri.fish)
- <a id="yt"></a>**`yt_summarize` / `yt_chat`: talk about a YouTube video.**
  These get a video's transcript from
  [`yt-transcript`](https://github.com/HefKer/nixos-config#yt-transcript),
  whose options go after the video. `yt_summarize` has the local `utility`
  model summarize it, falling back to `gpt-oss-20b` (which unloads `coder`)
  for a transcript too long for it, so injected text in the transcript meets a model with no tools;
  `--claude` sends it to Claude Haiku instead. `yt_chat` opens a Claude Code
  session about it.
  [`yt_summarize.fish`](.config/fish/functions/yt_summarize.fish),
  [`yt_chat.fish`](.config/fish/functions/yt_chat.fish)
- <a id="ask-local"></a>**`ask_local`: pipe text to a local model.**
  `ask_local [-m model] <instruction> < input` sends the instruction as the
  system message and stdin as the user message to llama-swap's
  OpenAI-compatible API, printing the reply; exit status 2 means the input and
  answer outgrew the model's context, so a caller can retry on a larger one.
  [`ask_local.fish`](.config/fish/functions/ask_local.fish)
- <a id="commit-draft"></a>**`commit_draft`: a local model drafts the commit message.**
  It sends the staged diff and recent commit subjects, as style examples, to the
  local `utility` model and opens its one-line draft in `git commit`'s editor;
  arguments pass on to `git commit`. A diff too large to send whole is
  summarized file by file first.
  [`commit_draft.fish`](.config/fish/functions/commit_draft.fish)

### Shell

- <a id="alt-t"></a>**`Alt+T`: the tldr page for the command being typed**,
  printed under the prompt the way fish's `Alt+W` prints a summary, with the
  command line left as it was. It skips `sudo`, tries a subcommand's page
  first (`git commit`), and with no page falls back to the `whatis` line.
  [`__tldr_current_command.fish`](.config/fish/functions/__tldr_current_command.fish)
- <a id="cd"></a>**`cd` through zoxide**, so plain `cd` also trains zoxide's
  database. [`cd.fish`](.config/fish/functions/cd.fish)
- <a id="rm"></a>**A safer `rm`** that asks once for 3+ files and reports what
  it removed. [`rm.fish`](.config/fish/functions/rm.fish)
- <a id="blank-line"></a>**A blank line between commands that the transient
  prompt doesn't draw over.** It's printed from a postexec hook instead of
  starship's `add_newline`.
  [`50-hooks.fish`](.config/fish/conf.d/50-hooks.fish) ·
  [e537aa1](https://github.com/HefKer/dots/commit/e537aa1)
- <a id="vi-clipboard"></a>**vi normal mode on the system clipboard.** `p`/`P`
  paste it (text only, so an image pastes nothing), and every yank (`yy`, `yw`,
  `y` + any motion, visual `y`) copies to it as well as the kill ring, while
  `d`/`c`/`x` leave it alone. fish has no read of its kill ring, so each yank
  bind is fish's own, wrapped to yank once more, read what that inserted, and
  undo it. [`22-clipboard.fish`](.config/fish/conf.d/22-clipboard.fish)
