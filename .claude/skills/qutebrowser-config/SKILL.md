---
name: qutebrowser-config
description: qutebrowser package (`dots/qutebrowser`): which module to edit, how to reload config, GUI-written state, and qute-sandbox for running a throwaway instance. Use when changing, testing or debugging anything in qutebrowser: settings, binds, userscripts, sessions, pages.
---

# qutebrowser config (dots)

Before proposing, adding or changing a bind, read `docs/agents/binds.md`.

## Edit the right module

`config.py` is a dispatcher — it `config.source()`s split modules (`appearance`, `privacy`, `filepicker`, `binds`, `search_engines`, …). Make changes in the module that owns the setting; don't pile them into `config.py`.

Themes are a Python package under `themes/`.

## Reload

- `ce` → config-edit
- `cs` → plain `config-source`: layers the config onto the live state, so deleted or renamed binds linger.
- `cc` → `config-source --clear`: resets every setting and binding to qutebrowser's defaults, then re-runs `config.py`. `config.py` loads `autoconfig.yml` first, so GUI-set settings survive the clear.

Prefer `cc` over telling the user to restart; `cs` is enough when a change only adds or edits settings and binds.

## Don't hand-edit

`autoconfig.yml` is state written by qutebrowser's own GUI/`:set` commands, and is gitignored. Changes belong in the Python config modules so they survive.

## Removing a keybind

Because `cc` clears first, it rebuilds bindings from qutebrowser's defaults plus the config as it is now, so the key's default status decides the edit:

- **Custom key** (absent from the defaults): delete its `config.bind()` line; `cc` drops it. `config.unbind()` on such a key errors with `Can't find binding`.
- **Default key overridden by the config** (e.g. `d`, `u`): deleting the line restores qutebrowser's default action.
- **Default key to disable**: keep `config.unbind("key")` in the config permanently.

The defaults are listed under `bindings.default` in `qute://help/settings.html`.

## Userscripts

A Python userscript writes to `QUTE_FIFO` only through `userscripts/qutefifo.py` (`send`, `message`), and puts free text in a command line only through `text_arg` and a URL only through `url_arg`. qutebrowser splits FIFO lines on `;;` before quoting counts, so a raw page title or URL can add commands.

## Testing in a live page

To try a userscript, keybind or config change in a real page, or to debug a page (memory growth, crashes, DevTools protocol, local test pages), use `dots/scripts/qute-sandbox` (`--help` has the commands). It runs the repo's config in a throwaway instance inside a headless cage, so the window stays off the user's screens and `shot` shows the page; it leaves the user's browser alone; `--profile` covers pages that need the user's logins, and `start -- <args>` passes qutebrowser flags such as `--debug`. Use it rather than a hand-rolled `qutebrowser --basedir`.

## Editor integration

`<Ctrl-e>` opens the external editor: wezterm running nvim.

## YouTube anti-adblock

When YouTube detects the adblocker, or before changing `greasemonkey/youtube-*.js`, read [`youtube-adblock.md`](youtube-adblock.md). It lists what YouTube detects and how to bisect a new trigger in a throwaway instance.
