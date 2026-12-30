# claude

[Claude Code](https://claude.com/claude-code)'s config: global `CLAUDE.md`,
keybindings, statusline, hooks and the launch guard. `settings.json` stays in
`~/.claude`, since Claude Code rewrites it.

`mods/` isn't in the link set: Claude Code reads each mod straight from here,
named in `~/.claude/settings.json`:

```json
"env": { "CLAUDE_CODE_PLUGIN_DIRS": "~/nixos/dots/claude/mods/session-look" }
```

`hooks/make-colors.js` and its `.d.ts` are copied unedited from Claude Code's
`plugin-authoring` skill. After an update that changes the app's colours, copy
them again.

## Session colours

A desktop session starts in Everforest. Its first message goes to Haiku, which
names the topic; a message too vague to tell leaves it for the next one, three
at most. `/look <topic>` sets it by hand, `/look auto` guesses again, `/look`
lists them. The pick is kept with the conversation.

| Topic | Palette |
|---|---|
| config | Everforest soft |
| ricing | Rosé Pine |
| modding | Gruvbox |
| gaming | Tokyo Night |
| research | Nord |

`claude plugin test dots/claude/mods/session-look` checks that the app will
paint every palette.

## Worth stealing

- <a id="session-look"></a>**The Claude desktop app, coloured by topic.** A
  mod that gives Code sessions Everforest soft, matching DankMaterialShell, and
  another palette when the first message is about ricing, modding, gaming or
  research, so a glance tells sessions apart. Menus and cards sit closer to
  the page than each palette's own steps, because the app ignores a theme whose
  text contrast drops under 3:1.
  [`register.ts`](mods/session-look/hooks/register.ts),
  [`palettes.ts`](mods/session-look/hooks/palettes.ts)
