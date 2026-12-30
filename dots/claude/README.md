# claude

[Claude Code](https://claude.com/claude-code)'s config: global `CLAUDE.md`,
keybindings, statusline, hooks and the launch guard. `settings.json` stays in
`~/.claude`, since Claude Code rewrites it.

`mods/` isn't in the link set: Claude Code reads each mod straight from here,
named in `~/.claude/settings.json`:

```json
"env": { "CLAUDE_CODE_PLUGIN_DIRS": "~/nixos/dots/claude/mods/session-look:~/nixos/dots/claude/mods/session-desk" }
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

## Open steps and /keep

`session-desk` adds a row above the prompt: how many steps are open, and how
long the prompt cache stays warm, with a button to keep it. The reply style is
at the right end of the line under the message box.

- **Open steps:** after each reply Haiku reads it for what only you can do, or
  must decide, and ticks off what your message or the reply shows is finished.
  `/steps` opens the panel, `/steps <text>` adds one. The list is kept with the
  conversation.
- **`/keep 2h`** (`90m`, `off`, 8 hours at most) sends a one-word request
  shortly before the cache would expire, until the time is up. The app pauses a
  session 30 minutes after you leave it unless a background task runs in it, so
  this starts a `sleep` there and stops it at the end. The computer has to stay
  awake.
- **Style:** the button lists the output styles and switches this session
  through the app's own tool, from the next message on.

## Worth stealing

- <a id="session-look"></a>**The Claude desktop app, coloured by topic.** A
  mod that gives Code sessions Everforest soft, matching DankMaterialShell, and
  another palette when the first message is about ricing, modding, gaming or
  research, so a glance tells sessions apart. Menus and cards sit closer to
  the page than each palette's own steps, because the app ignores a theme whose
  text contrast drops under 3:1.
  [`register.ts`](mods/session-look/hooks/register.ts),
  [`palettes.ts`](mods/session-look/hooks/palettes.ts)
- <a id="open-steps"></a>**What a long reply leaves for you to do, as a tick
  list.** Haiku reads each reply for commands to run and questions to answer,
  leaves out offers and tips, and strikes what later messages settle, so a
  manual step buried mid-reply stays in sight until it's done.
  [`steps.ts`](mods/session-desk/hooks/steps.ts)
- <a id="keep-cache"></a>**`/keep 2h`: the prompt cache survives lunch.** The
  hour-long cache is renewed by a one-word request on the session's own
  prefix five minutes before it expires, which costs a cache read in place of
  writing the whole conversation again; a background `sleep` stops the app
  from pausing the session meanwhile, and both stop by themselves.
  [`register.tsx`](mods/session-desk/hooks/register.tsx)
