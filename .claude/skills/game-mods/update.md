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
3. **Report** that table, broken and unknown first, and offer per mod: update it (SKILL.md
   steps 3–5 for the newer file), or hold it with ADR 0016's
   `hold = { hash = <its current hash>; why = "<report link>"; }`, which drops it and its
   dependents until a newer file changes the hash.
4. **Bump `build`** to the installed `buildid` once every entry is works, update or held
   (updates and holds applied). Until then the update guard launches the game vanilla;
   `mods-pick <game> <selection> --ignore-build` runs the mods once anyway. The rebuild
   clears each selection's stale writable dir at its next launch, keeping its settings.
