# Publishing an own mod

For Nexus, the Workshop, Modrinth and the like. Suggest it only for a mod the user has played with
for a while and that no existing mod equals; the user decides, and approves the page's text.

1. **Its own repo.** Version numbers make it a project under
   `~/nixos/docs/adr/0010-where-new-software-goes.md`: graduate it with the `new-software` skill's
   steps (`~/nixos/pkgs/new-software/skill/GRADUATION.md`). Shared code goes in as a copy.
2. **Other people's setups.** Remove what assumes this one: paths, hosts, tools on `PATH`, another
   own mod. Options stay as they are; hypothetical users add none.
3. **Versions.** Semver, where a major version means the user has to do something, such as redo
   settings. A `CHANGELOG.md` in the player's words. The game versions listed are those it was
   played on.
4. **A clean run.** A fresh install, default settings, no other mods.
5. **The page.** What the player gets, what it touches (save, server, other players), how to remove
   it and what that costs, known clashes, which log to attach to a report, and the support stance:
   fixed when the user hits it or has time.

Done when the published file is the one the clean run used.
