# lazygit

[lazygit](https://github.com/jesseduffield/lazygit) is a terminal UI for git.
`config.yml` is `lazygit --config`'s defaults with every option commented out,
and only the lines I changed uncommented. Colours are ANSI names, so they follow
the palette DMS generates for WezTerm: `cyan` is the DMS accent. herdr-lazygit's
sidebar pane loads this file first, then lays its own layout and keys over it.

## Worth stealing

- <a id="herdr-split-edit"></a>**`E` edits the selected file in a herdr split
  beside lazygit.** `e` still edits in lazygit's own pane. It calls the same
  script as yazi's herdr opener.
  [`config.yml`](.config/lazygit/config.yml)
- <a id="prune-merged"></a>**`X` deletes every branch merged into main, and
  its worktree.** It asks first, then reports each deletion in a popup. A
  branch stays, with its worktree, when the worktree holds anything
  uncommitted, untracked or ignored, or when the branch was never committed
  to: git calls a branch just created at main merged.
  [`git-prune-merged`](../scripts/git-prune-merged)
- <a id="ai-commit"></a>**`C` commits with an AI-written message, even
  outside herdr.** It runs herdr-lazygit's picker full-screen, where Haiku
  offers three messages to pick or edit. Inside the plugin's herdr pane, the
  plugin's own split-pane `C` takes over.
  [`config.yml`](.config/lazygit/config.yml)
