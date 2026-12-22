# Re-checking a mod list after a game update

1. **List what the game runs.** The list's entries name each archived file; `mod list` prints
   every archived file's source and version, and `/games/mods/archive/<sha256>/record.json`
   holds its source ids (`source`, `game`, `mod`, `file`, `page`).
2. **Check each mod against the new patch** at its source, per [`sources.md`](sources.md):
   a newer file than the archived one, and whether the author or the issues say the archived
   version works on the new patch. Frameworks first (on Cyberpunk: RED4ext, CET, redscript,
   ArchiveXL, TweakXL, Codeware), since a broken one breaks every mod that `requires` it.
   Done when every entry is **works**, **update** (newer file named), **broken** (no fix yet,
   with the report) or **unknown** (nothing said since the patch).
   Mods also get newer files between patches: whenever this skill runs for a game, do this
   check for its list and offer an update only where it fixes something the user has met or
   supports the installed patch. Nothing updates without their OK.
3. **Report** that table, broken and unknown first, and offer per mod: update it (SKILL.md
   steps 3–6 for the newer file), or hold it with ADR 0016's
   `hold = { hash = <its current hash>; why = "<report link>"; }`, which drops it and its
   dependents until a newer file changes the hash.

   A hold removes the mod from the world, so a **permanent** mod ([`notes.md`](notes.md)) is
   never held on your own call, nor is one it `requires`. While it is broken its selection
   stays on the old `build`, launching vanilla on vanilla's own saves; the user chooses between
   waiting and the author's removal steps.
4. **Load test.** Have the user start each selection with
   `mods-pick <game> <selection> --ignore-build --launch` as far as the main menu, then read
   the logs as in [`debug.md`](debug.md). An unknown mod stays on when it loads clean and
   nobody reports breakage, labelled **loads, not played**. With a permanent mod in the
   selection, copy its `owned` dir aside before a world is opened.
5. **Bump `build`** to the installed `buildid` once every entry is works, update, held or
   loads clean (updates and holds applied). `build` covers the whole list, so a selection
   kept waiting by a permanent mod keeps the others waiting too: say so when offering the
   choice. Until the bump the update guard launches the game vanilla;
   `--ignore-build` runs the mods once anyway. The rebuild clears each selection's stale
   writable dir at its next launch, keeping its settings.
