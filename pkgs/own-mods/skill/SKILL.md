---
name: own-mods
description: "The user's rules for mods they write: game mods, Vencord plugins, Minecraft mods. Use when writing, changing or publishing one, or deciding its binds, settings, logging, tests or name."
---

# Own mods

An **own mod** is one the user wrote, for any program that loads others' code into itself. An
**installed mod** is someone else's: in a game with a mod list, that is the `game-mods` skill in
`~/nixos`. Terms are in `~/nixos/GLOSSARY.md`, under Mods and Game mods.

Read the platform's file first; it has the template, the build and where these rules land in code:

- Palworld: [`platforms/palworld.md`](platforms/palworld.md)
- Sun Haven, and other Unity games on BepInEx: [`platforms/bepinex.md`](platforms/bepinex.md)
- Vesktop: [`platforms/vencord.md`](platforms/vencord.md)
- Minecraft: [`platforms/fabric.md`](platforms/fabric.md)

A mod is done when every section below holds for it, and the user has the one thing to try in game.

## Binds

Follow [`BINDS.md`](BINDS.md) before adding any trigger, menu or command. The short form: a mod
that acts by itself beats one with a bind.

## Settings

An option exists only when it is one of:

- a **trigger**;
- a **matter of taste** the user would plausibly set differently: a range, a scale, a tint;
- a **list of game content** a patch may change;
- an **off switch**, one per automatic behaviour, so a broken part goes off alone.

Everything else is a constant in the code: timings, paths, debug flags, "someone may want this".
Defaults are the user's own preferred values, so a fresh install needs no setup.

One named value per line, with a comment above saying what the player sees change: managers that
read settings files turn that into a control and its description. Pick up edits without a restart
where that is safe. A missing or wrong value falls back to its own default and logs a line;
while running, a broken file or wrong value keeps the one in use.

**Mod settings** are what the user chose; **mod state** is what the mod remembers by itself. Keep
them in separate files. The mod writes only its state, per world where it is about a world, and
outside the save; deleting it makes the mod forget and nothing worse. The settings file is written
by the user or a settings manager.

The settings screen is the first of these that exists: the program's standard one (Mod Menu, MCM,
Vencord's plugin settings), a manager that reads settings files, or just the file. A screen built
for one mod is never the answer. A manager of our own is, once neither exists for a game whose
settings the user changes often; it reads files, so it covers installed mods too.

## Breaking

Build on the sturdiest thing that does the job: the platform's API, then the program's named
functions and data, then replaced assets, then memory addresses and matched minified code. A
fragile mod is fine when breaking costs a convenience. One whose breaking or removal damages a
world needs the user's OK first, with its exit steps.

- **Check for what the mod needs**, not for a version: a harmless update then changes nothing.
- When a check fails, turn off the **smallest part that is safe to lose**, leave the program as it
  was, and tell the user on screen, once per launch, in plain words: "Recipe Hider: hiding is off,
  the game changed".
- A mod that writes to a save or sends something to a server turns off **whole** when any check fails.

## Logging

One line at load (name, version if it has one, which parts are on or off), one per distinct
failure, each starting with the mod's name. Repeats are silent. Extra logging added to hunt a bug
comes out before the commit.

## Tests

Before the user is asked to play it:

1. its rules, tested without the program;
2. its real entry point against a stand-in for the program, including the program answering
   nothing, a restart, and a menu closing midway.

A platform file says where the second isn't possible and what stands in for it. A bug the user
hits becomes a failing test first, wherever the stand-in can reproduce it. Only the user playing it
makes it **tested here**; until then, say it is untested.

## Dependencies

The loader and the platform's standard API. Shared code is copied in at build. Another mod is
optional and looked up while running, never imported. A library is worth it when it saves
substantial work, such as a settings screen.

## Name and place

The name says what the player gets ("Recipe Hider", "Cage Walk-In"), without author or platform.
The internal id is fixed once the mod has saved anything under it. A personal mod lives with the
platform's others, started from its template.

## Personal, then published

Every own mod starts **personal**: built for this setup, in public source under a license, no
support promised, no version number; its commit and its test mark say what it is. Publishing is a
step the user picks per mod: [`PUBLISHING.md`](PUBLISHING.md).
