# Vesktop (Vencord userplugins)

One repo per plugin under `~/dev/vesktop-mods`, whose `README.md` explains the build host. Read the
plugin's own `AGENTS.md`. Nix builds them all into Vencord in `~/nixos/pkgs/vencord-userplugins`.

- **Binds**: the plugin offers its actions as functions, and QuickActions (`vc-actions`) adds an
  action that calls them. QuickActions ships no default hotkeys, and holds the leader, the hint,
  the palette and the cheat sheet. Global binds belong to niri.
- **Settings**: `definePluginSettings`, which is the standard screen. State goes in its own store,
  out of that screen.
- **Another plugin**: `Vencord.Plugins.plugins.<Name>`, looked up when called.
- **Breaking**: Discord updates without warning and nothing guards the launch, so the plugin's own
  checks are all there is. A patch must match exactly once. On failure Discord's own behaviour goes
  on, and the user gets a toast or QuickActions' overlay.
- **Tests**: rules in plain modules beside a `*.test.ts`; `pnpm build` and `pnpm test` in the build
  host. No stand-in runs a whole plugin, so list what the user should try in Vesktop.
- **License**: GPL-3.0-or-later, as Vencord's.
