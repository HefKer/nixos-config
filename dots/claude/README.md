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

`session-desk` adds a row above the prompt: how long the prompt cache stays
warm, with a menu to keep it for 1 to 8 hours. At the right end of the line
under the message box are the steps button, always there and counting the open
ones, the issues button, and the reply style.

- **Open steps:** after each reply Haiku reads it for what only you can do,
  decide or test, and ticks off what your message or the reply shows is
  finished. A step asked for again stays one step, and a rebuild ticks itself
  off once the running system carries the commit. `/steps` opens the panel,
  `/steps <text>` adds one. The list is kept with the conversation.
- **Where the session stands:** the panel says when it looks finished, parked or
  on hold, and why. **Archive** waits until you leave the session, since the app
  keeps one on screen out of the archive.
- **Filing:** with sidebar sections named `Waiting on me` and `Later`, a session
  with open steps goes in the first, a parked or held one in the second, and any
  other in none. One you pinned or moved by hand stays where you put it.
- **`/keep 2h`** (`90m`, `off`, 8 hours at most) sends a one-word request
  shortly before the cache would expire, until the time is up. The app pauses a
  session 30 minutes after you leave it unless a background task runs in it, so
  this starts a `sleep` there and stops it at the end. A cache already cold is
  refused, with how long ago it went. The computer has to stay
  awake.
- **`/warm`**, or a click on the cache time above the prompt, lists the day's
  sessions by how long their cache has left, with their size and a button that
  opens each. It reads the saved conversations, so terminal and paused sessions
  count too; the times are worked out from the last reply, not asked of the
  server.
- **`/issues`** opens the open issues of the session's repo in a panel, with
  search, a label filter, each one's text and last comments, and **Ask**, which
  starts a message about it. `/issues niri` searches, `/issues 12` opens one,
  and the button brings the panel back as you left it.
  The tracker is the `backlog` project the folder is in
  (`~/.config/backlog/projects.yaml`), else the git remote's repo.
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
- <a id="self-filing"></a>**Sessions that file themselves in the sidebar.** A
  session with a step open for you moves to `Waiting on me`, a parked one to
  `Later`, through the desktop app's own tools; what you move by hand stays put.
  [`desk.ts`](mods/session-desk/hooks/desk.ts)
- <a id="warm-sessions"></a>**Which sessions still have a warm cache.** A panel
  of the desktop app lists them, the first to go cold on top, from the usage
  each saved conversation records. [`warm.tsx`](mods/session-desk/hooks/warm.tsx)
- <a id="issues-panel"></a>**The repo's GitHub issues beside the chat.**
  `/issues` lists, searches and shows them in a panel of the desktop app, from
  a separate tracker repo if the project has one, and **Ask** hands one to
  Claude. [`issues.tsx`](mods/session-desk/hooks/issues.tsx)
- <a id="keep-cache"></a>**`/keep 2h`: the prompt cache survives lunch.** The
  hour-long cache is renewed by a one-word request on the session's own
  prefix five minutes before it expires, which costs a cache read in place of
  writing the whole conversation again; a background `sleep` stops the app
  from pausing the session meanwhile, and both stop by themselves.
  [`register.tsx`](mods/session-desk/hooks/register.tsx)
