---
name: game-mods
description: Add, recommend or re-check mods for a Steam game in this repo's declared mod lists. Use when the user asks to add a mod to a game, what to mod in a game, or which mods a game update broke.
---

A game's **mod list** is `modules/roles/workstation/gaming/mods/<game>.nix`, registered in
that folder's `default.nix`; its schema is ADR 0016, and how selections deploy is ADR 0017.
The work ends with entries that build and the user's rebuild as the only step left.

Branches, each starting at step 1:

- **Add** ("add X to Y"): steps 1–5.
- **Recommend** ("what should I mod in Y"): step 1, then
  [`recommend.md`](recommend.md), then steps 3–5 for the picks the user keeps.
- **After a game update**: step 1, then [`update.md`](update.md).
- A game with no mod list yet: [`new-game.md`](new-game.md) before step 3.
- Every branch: the game's profile in [`games/`](games/), if it has one, for its loader,
  sides and quirks.

1. **Pin the game build.** Read `buildid` and `LastUpdated` from
   `steamapps/appmanifest_<appId>.acf` in the game's library (`/games/steam` or
   `~/.local/share/Steam`), then name the patch from the game's announcements:
   `curl -s "https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=<appId>&count=10&feeds=steam_community_announcements" | jq -r '.appnews.newsitems[] | "\(.date|todate) \(.title)"'`,
   the newest patch post dated before `LastUpdated`. SteamDB refuses scripted fetches.
   Done when you can write "patch P, build B, installed D".
2. **Research each mod** at its primary sources, per [`sources.md`](sources.md). Done when
   every mod, and every mod it requires down to the libraries, has:
   - its current name, page, and the file to fetch with its version;
   - the game patch it claims to support, set against step 1's patch;
   - any report since that patch of breakage, a replacement, or abandonment (description,
     changelog, issues);
   - its `side` and `type`, and its requirements mapped to list keys or new entries;
   - each fact tagged **verified** (read at the source) or **unverified** (a search snippet,
     or a source that refused you). Nexus's web pages 403, so a Nexus mod's posts and bugs
     tabs stay unverified unless the user reads them.

   A mod that predates the patch with reports of breakage, or that does the job of one
   already in the list, goes back to the user with the evidence before anything is fetched.
3. **Fetch** each new file with `mod fetch` (`mod` without arguments prints its usage),
   preferring GitHub or Thunderstore when the author publishes there too: those entries carry
   a URL Nix can fetch on its own. Done when `mod fetch` printed an entry for every new mod.
4. **Add the entries** to the mod list, keyed by the mod's name in kebab-case: the printed
   entry plus `side`, `type`, `requires` (sorted list keys), `root` when the archive nests the
   game's layout under a folder, `to` when its files land below the install root (a flat
   archive), `settings` globs for files it writes its options to, and `playthrough` (a list)
   for a mod that belongs to one. A FOMOD installer isn't run: each option picked with the
   user is its own entry on the same file, with its own `root` and `to`, requiring the core one. Done when
   `git add` on the list, then `scripts/check`, passes, and the game's mod tree builds:

   ```
   nix build --no-link '.#nixosConfigurations.desktop.config.programs.steam.config.apps."<appId>".wrapper.package'
   ```

   That builds the game's launch wrapper and with it every selection's tree. `scripts/check`
   only evaluates; the build is where a file outside the game's roots, or two mods shipping
   different copies of one file, fails. A mod outside its roots gets a `root` and `to`; a
   clash goes back to the user, naming both mods and the file, to settle with `overrides`.
5. **Hand back**: per mod, the version and its support for the pinned patch, its unverified
   facts, and which of the list's `selections` deploy it (its `side`, `type` and
   `playthrough` against each); the commit, made with `git commit -m … -- <paths>` and naming the patch and
   build checked; and the rebuild for the user to run.
