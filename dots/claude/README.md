# claude

[Claude Code](https://claude.com/claude-code)'s config: global `CLAUDE.md`,
keybindings, statusline, hooks and the launch guard. `settings.json` stays in
`~/.claude`, since Claude Code rewrites it.

`mods/` isn't in the link set: Claude Code reads each mod straight from here,
named in `~/.claude/settings.json`:

```json
"env": { "CLAUDE_CODE_PLUGIN_DIRS": "~/nixos/dots/claude/mods/everforest-look" }
```

`hooks/make-colors.js` and its `.d.ts` are copied unedited from Claude Code's
`plugin-authoring` skill. After an update that changes the app's colours, copy
them again.

## Worth stealing

- <a id="everforest-look"></a>**The Claude desktop app in Everforest.** A mod
  that gives the app's Code sessions Everforest soft, dark and light: page, text and
  accent are the ones DankMaterialShell draws. Menus and cards sit closer to
  the page than Everforest's own steps, and the warning fill is darker, because
  the app ignores a theme whose text contrast drops under 3:1.
  [`register.ts`](mods/everforest-look/hooks/register.ts)
