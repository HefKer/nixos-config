# Neovim

A [LazyVim](https://www.lazyvim.org/) setup. LazyVim does most of the work. What's
here is the extras I enable, a few fixes, and a **prompt pane** for writing to
Claude Code from Neovim.

![Neovim with the DMS-generated Everforest colorscheme](screenshots/editing.png)

| Path | What it holds |
|---|---|
| [`lazyvim.json`](.config/nvim/lazyvim.json) | Enabled LazyVim extras (languages, Claude Code, smear-cursor, …) |
| [`lua/plugins/`](.config/nvim/lua/plugins/) | Plugin specs on top of LazyVim, one file per topic |
| [`lua/config/`](.config/nvim/lua/config/) | Options, keymaps, autocmds, and the prompt pane |

[`LICENSE`](.config/nvim/LICENSE) (Apache-2.0) covers the code taken from the
[LazyVim starter](https://github.com/LazyVim/starter), mainly
[`lua/config/lazy.lua`](.config/nvim/lua/config/lazy.lua).

## Worth stealing

- <a id="csv"></a>**CSV and TSV as a table.** csvview.nvim switched on for
  every `.csv` and `.tsv`: columns aligned and coloured with virtual text, the
  header and first column pinned while scrolling, a `.csv`'s delimiter sniffed so
  `;` exports line up too, `if`/`af` field text objects, and `<Tab>`/`<CR>`
  moving between cells like a spreadsheet.
  [`csv.lua`](.config/nvim/lua/plugins/csv.lua)
- <a id="outline"></a>**`gO` in a picker.** Neovim's `gO` outline opens a
  location-list split; here it opens a snacks picker instead: help, man,
  markdown and checkhealth buffers list their headings (even with an LSP
  attached, so markdown gets headings rather than marksman's symbols), and
  other buffers their LSP symbols. `<leader>o` opens it too. A pick jumps in
  the window it was opened from, not the one snacks would choose, so split
  layouts stay put.
  [`outline.lua`](.config/nvim/lua/config/outline.lua)
- <a id="pr-merge"></a>**Merging a PR updates local `main`.** Merge, squash or
  rebase-merge a PR from Snacks.gh's actions menu and the local base branch
  fast-forwards to GitHub's: pulled in whichever worktree has it checked out,
  or moved with `git fetch origin main:main` where none does. Only for the
  repo nvim is in; a diverged branch or a dirty tree in the way is left alone
  with a warning. The PR's branch, if you have it locally, is deleted too,
  but only when every commit on it went into the PR and no worktree has it
  checked out.
  [`pr_merge.lua`](.config/nvim/lua/config/pr_merge.lua)
- <a id="clipboard-timeout"></a>**Clipboard that can't freeze nvim.** nvim's
  wl-clipboard provider waits on `wl-paste` forever, so an app that owns the
  selection but never sends its data hangs every nvim reading `+` or `*`.
  Here each paste runs under `timeout 1`.
  [`options.lua`](.config/nvim/lua/config/options.lua)
- <a id="prompt-pane"></a>**Prompt pane for Claude Code.** In
  [herdr](../herdr/), `prefix+a` opens an nvim scratch buffer zoomed over the
  Claude pane and moves Claude's unsent prompt into it. `<leader>as` sends the
  buffer to Claude. You get a full-screen editor for long prompts.
  - Claude's last reply sits rendered above the prompt, read from the session
    transcript. A reply is every text block of its turn, tool calls left out,
    shown as it lands without moving your place; when the turn ends, its last
    block is put at the top of the viewer, the text before it one scroll up.
    `Alt+j/k/u/d` scroll it from the prompt, even in insert
    mode, and `[r`/`]r` step through earlier replies. Replies Claude ends
    several turns with, with no prompt of yours between (a background task
    finishing, say), join the one shown under a rule, keeping your place in it,
    so none is skipped behind the newest. So does the recap Claude writes when
    you come back after being away (`awaySummaryEnabled`).
  - The transcript is the one of the Claude running in the tab's agent pane,
    found through Claude's own record of its live process (rechecked every two
    seconds, so a restarted Claude is followed); a fresh Claude shows that it
    has no reply yet. A record counts only when its process is in this pane of
    this herdr server, since every server numbers its panes from the same ids.
    [`config/prompt_session.lua`](.config/nvim/lua/config/prompt_session.lua)
  - Open issue and PR buffers (`gh://`, Snacks.gh) are refetched once a `gh`
    command of Claude's that changes one (close, comment, edit, `gh api`, ...)
    finishes, so a closed issue doesn't still show open.
  - The prompt is saved as you type, synced to disk, to
    `~/.local/state/nvim/claude-drafts/<session-id>.md`, and deleted once sent.
    A crash, reboot or power cut doesn't take it: the next `prefix+a` in the tab
    herdr resumes brings it back. `<leader>ad` picks from every other saved
    draft, for a pane that's gone, named by the project its session ran in.
  - Tables in the reply are redrawn as box grids whose cells wrap to fit the
    pane, so a wide table never breaks mid-row; quoting or yanking one takes its markdown,
    and a link in a cell stays a link `gx` opens.
  - `<CR>` in the reply quotes the list item, code block, table or paragraph
    under the cursor onto the end of the prompt, wherever its cursor was (a
    visual selection quotes just that), with an empty line under it to answer on. On a
    table's body row it quotes that row under the table's header; on the header or a
    border, the whole table. Quotes in the prompt are dimmed.
  - `<CR>` in a file opened in the pane quotes the same way (in other filetypes than
    markdown, the paragraph), under a quoted `@path#L10-20` naming its source lines.
  - `<leader>gi` in the reply opens every issue the block under the cursor
    names (`#n`, `owner/repo#n`, or a table row starting with a number, as a
    triage batch does) as buffers in a split beside it, the first shown and
    the rest a `<S-l>` away; on a selection, the issues it names. All are
    fetched at once, so each is ready when you switch to it, and an issue's
    buffer is deleted once it's seen closing (your `c`, or Claude's
    `gh issue close`).
  - `<leader>aq` quotes the whole reply, and `<leader>aQ` strips the quoted
    lines again, leaving only what you wrote.
  - The reply's bar shows the model and effort level (`Opus 5.5 medium`), whether Claude is working, idle or blocked, with the
    tool call it's on while working (`working Edit prompt.lua`), its context in
    tokens, and 5-hour and weekly usage with the time to each reset,
    which the Claude statusline the pane covers shares in
    `$XDG_RUNTIME_DIR/claude-statusline/`.
  - <a id="permission-mode"></a>The reply's bar also shows Claude's permission
    mode (`plan`, `acceptEdits`, `auto`) when it isn't default, and
    `<leader>am` cycles it, as Shift+Tab in Claude's pane does. The transcript
    records the mode only as a turn starts, so the bar also reads the mode line
    under Claude's input box: a cycle shows within a second, made from here or
    in Claude's pane. [`config/prompt.lua`](.config/nvim/lua/config/prompt.lua)
  - The prompt's bar names Claude's directory and git branch
    (`~/nixos on main`), since the pane hides the statusline that shows
    them: writing to the agent in the wrong repo is easy with several tabs open.
  - `<leader>ak` swaps the reply for Claude's task list, rebuilt from its task
    tools in the transcript and updated as it works; the bar counts done tasks.
  - Each bar ends with its binds, most-used first, as many as fit on one line.
    `<leader>a?` lists the bar's binds in a picker: `Enter` shows or hides one,
    `Alt+j/k` reorders them, which decides which fit, and `Ctrl+E` opens their
    defaults in `prompt.lua`. Changes are kept in `claude-prompt-hints.json` under
    nvim's state dir, merged over the defaults.
  - `<leader>ap` in any other nvim in the tab adds `@file`, or `@file#L10-20`
    for a selection, to the draft, relative to Claude's directory. It opens the
    prompt pane first if there isn't one, and focuses it to keep writing.
  - `/skill` and `@file` complete as they do in Claude's own input. Every line
    of the leading command block also completes the built-in, custom and plugin
    commands, with their descriptions. Both look up Claude's directory without
    waiting on herdr, so typing never stalls.
  - A draft starting with `!` runs in Claude's bash mode, as typing `!` in its
    input does: Claude reads the leading `!` of the send's paste the same way.
  - Slash commands leading the draft are a command queue: each is sent on its
    own, once the one before has finished (`/clear` once Claude is on the new
    session), and then the prose. `/clear`, `/model opus`, then a question, in
    one send. A command directly followed by text takes it as arguments. The
    queue runs in the background with its progress in the reply's bar, and
    pauses at a dialog or permission prompt (below), going on once it's
    answered. [`config/prompt_queue.lua`](.config/nvim/lua/config/prompt_queue.lua)
  - <a id="interrupt"></a>`<leader>ai`, or `Alt+c` even in insert mode,
    interrupts Claude's turn from the prompt pane, as Esc in its own pane does,
    and the reply's bar says so for a moment. A running command queue stops
    too, whatever it was waiting on, and what it hadn't sent yet goes back at
    the top of the draft. With Claude idle it only says so.
  - <a id="pending-call"></a>While Claude is blocked on a tool call, the reply
    gives way to the call: Bash's command, an edit's diff, the questions with
    their numbered options, or the plan to approve, then the dialog's own
    options. `<leader>ay` answers yes, `<leader>aY` yes and don't ask again,
    `<leader>an` no (Esc), `<leader>a1`..`<leader>a9` an option, each checked
    against the options on Claude's screen first, so a dialog laid out
    differently only notifies. Once answered, the reply is back. Claude can hold
    a call back from its transcript until it's answered; the dialog as its
    screen shows it stands in, diff and plan included. A send refused while
    blocked points at the binds; a queue reaching such a dialog waits for the
    answer. Free-text answers ("Type something", "Tell Claude what to change")
    are left to Claude's pane, through `<leader>ac`.
    [`config/prompt_pending.lua`](.config/nvim/lua/config/prompt_pending.lua)
  - <a id="hand-off"></a>When Claude opens a dialog the prompt pane can't answer
    (`/model`'s picker, or one whose options can't be read off the screen), the
    prompt pane hands off: Claude's pane comes up zoomed and focused, and once
    the dialog is answered the prompt pane is zoomed and focused again, the
    queue picking up where it paused. A send Claude refuses at such a dialog
    hands off too, and is sent once you're back. `<leader>ac` (or
    `:ClaudePane`) hands off on purpose, coming back once a dialog you open there closes. Only from a
    focused prompt pane; going elsewhere, or back by hand with the dialog still
    up, abandons the hand-off and puts the paused queue back in the draft.
    [`config/prompt_handoff.lua`](.config/nvim/lua/config/prompt_handoff.lua)
  - `<leader>ah` picks from every prompt sent before, newest first with its
    directory, and `<leader>at` from the templates in
    [`prompts/`](.config/nvim/prompts/), which put the cursor at their `$0`.
  - <a id="stash"></a>`<leader>al` stashes the pane's Claude session to come
    back to, with an optional note and the draft; `<leader>aL` stashes it and
    closes the agent, the prompt pane, and their tab if nothing else is in it.
    `<leader>aH` (or `:ClaudeSessions`) picks from every session on the machine,
    both accounts: stashed first, then this project's, then the rest, newest
    first, previewing the conversation. Enter resumes the pick in a new herdr
    tab, in its directory, under its own account, with the prompt pane over it
    and the stashed draft back in place; `Ctrl+X` unstashes without resuming.
    herdr's [`ctrl+alt+t`](../herdr/README.md#new-claude-tab) menu opens it too.
    [`config/prompt_stash.lua`](.config/nvim/lua/config/prompt_stash.lua)
  - <a id="reply-buffer"></a>A file opened in the pane takes the reply's
    window, and the reply is a buffer like it: the buffer line lists it as
    `Claude` beside the files, without the draft. `<leader>ar` flips between
    the reply and the file that covered it last, and `<S-h>`/`<S-l>` from the
    prompt step the window above through them all, leaving the cursor in the
    prompt.
  - `Ctrl+V` with an image on the clipboard saves it to
    `$XDG_RUNTIME_DIR/claude-prompt-images/` and inserts its absolute path as an
    embed, previewed inline, for Claude to Read from any cwd.

  ![The prompt pane: Claude's reply above, two quoted list items answered in the prompt below](screenshots/prompt-pane.png)

  [`config/prompt.lua`](.config/nvim/lua/config/prompt.lua),
  [`config/prompt_source.lua`](.config/nvim/lua/config/prompt_source.lua),
  [`config/prompt_table.lua`](.config/nvim/lua/config/prompt_table.lua),
  [`config/prompt_stash.lua`](.config/nvim/lua/config/prompt_stash.lua),
  [`config/prompt_handoff.lua`](.config/nvim/lua/config/prompt_handoff.lua),
  [`config/prompt_pending.lua`](.config/nvim/lua/config/prompt_pending.lua),
  [`config/prompt_session.lua`](.config/nvim/lua/config/prompt_session.lua),
  [`prompts/`](.config/nvim/prompts/),
  [`plugins/img-clip.lua`](.config/nvim/lua/plugins/img-clip.lua),
  [`scripts/claude-prompt`](../scripts/claude-prompt) ·
  [d3a5b24](https://github.com/HefKer/dots/commit/d3a5b24),
  [3a8052e](https://github.com/HefKer/dots/commit/3a8052e),
  [62b92e1](https://github.com/HefKer/dots/commit/62b92e1),
  [cb67a01](https://github.com/HefKer/dots/commit/cb67a01),
  [4eec5ac](https://github.com/HefKer/dots/commit/4eec5ac)
- <a id="habit-capture"></a>**Habit capture.** When you sense a better way
  existed, `<leader>hh` (or `:VimCapture`) asks what you were trying to do and
  appends an entry to a Vim inbox in the Obsidian vault: the last ~30 keys, the
  mode, file, and the text before and after them (the changed lines with context,
  or the cursor's surroundings when the keys only moved it). Buffers that may
  hold secrets (`*.age`, `*.gpg`, anything under `/tmp` or `/dev/shm`) give the
  note alone. `<leader>hi` opens the inbox; a Claude skill answers each entry
  with the idiomatic keys and files it as a drill.
  [`config/habit_capture.lua`](.config/nvim/lua/config/habit_capture.lua)
- <a id="config-reload"></a>**Reload the config in every running nvim.**
  `:ConfigReload`, or [`scripts/nvim-reload`](../scripts/nvim-reload) for every
  nvim at once over their sockets, unloads the `lua/config/` modules and runs
  options, keymaps and autocmds again, so an edit reaches open sessions without a
  restart. An open prompt pane survives it: the old module stops its timers,
  watcher and autocmds and closes the reply, and the new one takes over the
  prompt window, text and all. Plugin specs still need a restart.
  [`config/reload.lua`](.config/nvim/lua/config/reload.lua)
- <a id="markdown"></a>**Obsidian-style markdown.** On top of LazyVim's markdown
  extra, marksman resolves `[[wikilinks]]` by file name as Obsidian does and hides
  unresolved-link errors inside a vault, and markdownlint is cut down to rules
  that catch broken markdown rather than style.
  [`plugins/markdown.lua`](.config/nvim/lua/plugins/markdown.lua) ·
  [d3126c1](https://github.com/HefKer/dots/commit/d3126c1)
- <a id="paste-image"></a>**Paste images into an Obsidian vault.** In a markdown
  buffer, `Ctrl+V` saves a clipboard image the way the Obsidian app does: into the
  vault's attachment folder from `.obsidian/app.json`, named `Pasted image
  <timestamp>.png`, embedded as `![[name]]`. Any other clipboard content pastes as
  text. snacks.image also searches that folder, so name-only embeds render inline.
  `<leader>fn` likewise asks for a name and opens the note in the folder the app
  creates new notes in.
  [`config/obsidian.lua`](.config/nvim/lua/config/obsidian.lua),
  [`plugins/img-clip.lua`](.config/nvim/lua/plugins/img-clip.lua),
  [`config/keymaps.lua`](.config/nvim/lua/config/keymaps.lua) ·
  [e929a19](https://github.com/HefKer/dots/commit/e929a19)
- <a id="rename"></a>**Rename a file by its name alone.** `<leader>cR` and the
  explorer's rename prompt hold just the file name, without the directory or
  extension, and keep both. [`config/rename.lua`](.config/nvim/lua/config/rename.lua)
- <a id="smart-splits"></a>**`Ctrl+h/j/k/l` across nvim splits and herdr panes.**
  This uses [smart-splits.nvim](https://github.com/mrjones2014/smart-splits.nvim)
  v3 with a herdr backend. They work from insert mode too, leaving it first, and
  take `<C-k>` back from LSP and blink signature help.
  [`plugins/smart-splits.lua`](.config/nvim/lua/plugins/smart-splits.lua),
  [`config/keymaps.lua`](.config/nvim/lua/config/keymaps.lua) ·
  [46c0d28](https://github.com/HefKer/dots/commit/46c0d28)
- <a id="dms-colors"></a>**Fixing a generated colorscheme without editing it.**
  DankMaterialShell rewrites `colors/dms.lua` on every theme change, so the
  contrast fixes for `NonText` and `Visual` are reapplied after the colorscheme
  loads. [`plugins/colorscheme.lua`](.config/nvim/lua/plugins/colorscheme.lua) ·
  [1ead013](https://github.com/HefKer/dots/commit/1ead013)
- <a id="images"></a>**Full-size images on demand.** Markdown images show
  inline, which is small and soft, since WezTerm blurs a screenshot it shrinks
  that far. `<leader>ci` on an image link opens the image in a near-fullscreen
  float. `gf` opens it in a buffer, and `gx` opens it in your image viewer.
  [`plugins/snacks.lua`](.config/nvim/lua/plugins/snacks.lua)
- <a id="gh-images"></a>**Images from private GitHub repos.** Snacks downloads
  a remote image with plain curl, so one in a private repo is a 404 and an issue
  that's only a screenshot shows only its link. GitHub file URLs (`blob`, `raw`
  and `raw.githubusercontent.com`) are fetched through `gh api` with your auth
  instead, in the background, into a cache keyed by URL, so an issue buffer or
  markdown file shows them and reopening it doesn't fetch again. A failed fetch
  warns once a session and leaves the link as it was. The other way, an image
  pasted into a snacks.gh comment or issue body is uploaded with
  `backlog upload` to the private attachments repo and embedded by URL, instead
  of saved as a local file GitHub can't see.
  [`config/gh_image.lua`](.config/nvim/lua/config/gh_image.lua) ·
  [`plugins/img-clip.lua`](.config/nvim/lua/plugins/img-clip.lua)
- <a id="session-cwd"></a>**`<leader>ql` restores this directory's session.**
  LazyVim's binding loads the newest session from any project; here it loads
  the current directory's. Nvim started under `/tmp` saves no session, so
  throwaway buffers never replace a real one.
  [`plugins/persistence.lua`](.config/nvim/lua/plugins/persistence.lua)
- <a id="scratch"></a>**One scratch note per project.** Snacks keys
  `<leader>.`'s note by directory and git branch, so a note written on one
  branch or worktree is gone from the next. Here it's keyed by the repo's
  common git dir, which every worktree shares, and filetype; outside a repo,
  by directory as before. A statusline badge counts the project's non-empty
  notes. Notes Snacks keyed by branch, or by a repo's subdirectory, stay
  where they were and open from `<leader>S`. [`config/scratch.lua`](.config/nvim/lua/config/scratch.lua),
  [`plugins/scratch-indicator.lua`](.config/nvim/lua/plugins/scratch-indicator.lua)
- <a id="issue"></a>**`<leader>gi` opens the issue you're working on.** It
  opens as a buffer through snacks' `gh`, with every comment: `a` comments, `c`
  closes, `<CR>` lists the other actions. The number comes from the label of
  the agent pane in the same herdr tab (`#155 …`), else from the branch's
  commits (`owner/repo#155`). The tracker can be a different repo from the
  code: it's looked up by directory in a small YAML file. `<leader>gI` lists
  that tracker's open issues, fetched once and filtered locally, where
  LazyVim's bind lists the git remote's repo and asks GitHub on every key.
  `<leader>gt` asks for one of the tracker's labels first, `<leader>gm` for
  one of its milestones, and `<leader>ga` lists closed issues too. Every list
  finds `168` or `#168` by number (snacks' own match text leaves the number
  out), and Enter opens each issue picked with Tab as its own buffer. Filters
  are typed as in Discord's search (`state:closed label:bug milestone:!x`,
  plus `reason:` and `author:`, and `no:milestone` / `no:label` for issues
  without one), with the field names and the values the
  fetched issues carry suggested as ghost text and taken with Tab. In the
  milestone list, `<c-x>` closes the one under the cursor. An issue with an
  open blocker has a lock before its title, and `blocked:yes` / `blocking:yes`
  narrow to those blocked or holding one up. Its buffer adds Blocked by and
  Blocking rows (open ones only), Parent, and Sub-issues (`2/5 done` and the
  open ones), all from fields gh has but snacks doesn't ask for; Enter or
  `gf` on a `#n` there, or `owner/repo#n` across trackers, opens it.
  [`config/issue.lua`](.config/nvim/lua/config/issue.lua)

- <a id="issue-swatches"></a>**No color swatches on issue numbers.** LazyVim's
  mini-hipatterns extra reads `#323` as the CSS color `#332233`. Its three-digit
  highlighter is skipped in markdown, text and commit messages, and kept
  everywhere else.
  [`plugins/hipatterns.lua`](.config/nvim/lua/plugins/hipatterns.lua)

## Using it yourself

- Mason is off for marksman, because Mason's build won't run on NixOS. The
  binary comes from Nix. On other distros you can let Mason install it.
- The prompt pane needs [herdr](https://herdr.dev) and Claude Code. The rest is
  plain LazyVim.
