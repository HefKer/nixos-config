# Where modding knowledge lives

| What | Where | Read by |
|---|---|---|
| Taste, across games | `preferences.md` | agents |
| Facts about the game: paths, loader, sides, quirks | `games/<game>.md` | agents |
| Every mod judged, and why | **living notes**, `/home/hefker/nixos/docs/research/<game>-mods.md` | agents |
| Keys and settings of what is installed | **cheat sheet**, `/home/hefker/nixos/.scratch/notes/<game>-mods.md` | the user |

One file each per game: new findings are merged into it, replacing what they supersede. Notes
and cheat sheet are gitignored; the skill's own files are public, so personal facts stay out
of them.

## Labels

Every mod in the notes carries one, for the exact file and game build it was judged on:

- **tested here**: the user saw it work in game on this build.
- **loads, not played**: it loaded with a clean log on this build, and no more.
- **claims this patch**: its author says so.
- **predates it**: released before the patch, with no word since.

A new file or a new build drops `tested here` and `loads, not played` back to one of the other
two. **permanent** is a mark beside the label: removing the mod costs a world something, named
in the entry with the author's removal steps.

## Living notes

Head: the build and date the facts were last checked on. Then:

- **Installed**: per mod, its source id, job, label, permanence, conflicts and open concerns.
- **Considered**: one line per mod not installed: source id, job, verdict (`later`, `held`,
  `rejected`), reason, and `Revisit when: <event>` where an event would change it.
- **Game facts**: mechanics and settings that answer an annoyance without a mod.
- **Compatibility**: clashes, shared hooks and assets, crash history.

Facts keep their **verified** or **unverified** tag and a link when the source id doesn't lead
there.

## Cheat sheet

The user opens it mid-game, from the launcher's `<title>: mod keys` entry, in an 80-column
window: keep table cells short. First **Keys**, one table per selection: key, what it does, mod.
Then a card per mod, a few lines: what it does for the player, how to use it, the settings
changed and why, where they live, and any caution. Last, where the logs are.

A question about a key or option is answered from here; when it can't be, read the mod's files
and add the answer.

## Profile

After each test, correct what it proved or disproved, with the build. A profile that still
calls something unconfirmed after a clean test costs every later agent the same check.
