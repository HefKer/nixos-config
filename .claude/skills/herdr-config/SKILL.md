---
name: herdr-config
description: herdr setup in this repo (`dots/herdr/`, its plugins and scripts): which host runs panes and binds, the per-session servers, applying and validating config, safe test servers. Use when editing herdr's config.toml or keybindings, writing a script a bind or pane runs, starting, stopping or testing a herdr server or session, working on herdr over SSH, or changing which herdr files are linked into $HOME. Not for driving panes and agents (that is the vendor `herdr` skill).
---

# herdr config (dots)

Before proposing, adding or changing a bind, read `docs/agents/binds.md`.

## The server host

Each session's server runs on the desktop as the user unit `herdr-server@<session>` (`homes/modules/herdr-server.nix`), even when the client is attached over SSH from another machine. Panes, binds, plugins and the scripts they run all execute on that **server host**, with the unit's environment. So a bind script opens no GUI window (a fuzzel picker lands on the desktop's screen and hangs the bind); prompt inside a pane instead, e.g. with fzf. Its `wl-copy` and `notify-send` reach the desktop, never the attached client.

## Test servers

A pane carries `HERDR_SOCKET_PATH`, which beats `HERDR_SESSION`, so a herdr command from a pane without `--session` reaches the live server hosting it, `herdr server stop` included. Test against a throwaway server instead: `~/nixos/dots/scripts/herdr-scratch [--config FILE] COMMAND…` starts one in a fresh temp dir, runs COMMAND against it, and removes the server, its panes and its files on exit (`--help` for the rest). Stop a real session's server only through its unit.

## Link safety

Only `config.toml` is linked, by the link set in `homes/modules/dotfiles.nix`. `~/.config/herdr/` is also herdr's **runtime state directory** — it holds `*.sock`, `*.log`, `session.json`, `release-notes.json`.

**Never link the whole `~/.config/herdr/` dir.** Add individual files to `dots/herdr/.config/herdr/`, each with its own entry in the link set.

## Upgrading herdr

herdr is installed by the flake: upgrade it there. Do **not** use the upstream `curl | sh` installer; it will fight the Nix-managed binary.

## Plugins

Plugins are registered by `homes/modules/herdr-plugins.nix`, whose sync writes `plugins.json` at rebuild: a plugin kept in the dotfiles (`dots/herdr/plugins/<name>/`) goes in its `localPlugins` list and stays editable without a rebuild; a third-party one is packaged under `pkgs/`. Use `herdr plugin link` only to try a plugin out: it lives in this machine's `plugins.json` alone.

## Applying and validating config changes

Each named session runs its own server, and a bare `herdr server reload-config` reaches only `default`. Apply edits to every running session with `~/nixos/dots/scripts/herdr-reload` (fish: `HRL`): one line per session, `ok` or its diagnostics, non-zero exit if any reported some.

Those diagnostics, the reload's JSON `diagnostics` array, are the real validator. `herdr config check` will catch unknown keys but **not** invalid values, so a config that passes `config check` can still be wrong.

## Key syntax gotchas

`herdr --default-config` prints the installed version's full schema: every bindable action with its default, including actions unset by default (commented `""`). Read it before searching docs or the binary.

Verify these against that output — the schema has changed across releases.

- The config table for bindings has been `[keys]`, not `[keybindings]`.
- The pipe binding is written as the literal `prefix+|`.
- `navigate_pane_*` bindings omit the `prefix` component.

If a binding silently does nothing after a reload, check `diagnostics` first, then re-read herdr's own docs for the current key schema.
