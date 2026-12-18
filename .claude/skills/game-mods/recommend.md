# Recommending mods for a game

1. **Frame the ask.** Note the types the user wants (ADR 0016's `visual`, `performance`,
   `qol`, `fix`, `content`), whether it is a **first playthrough**, and the side (solo, or
   joining others online). A first playthrough keeps the game as designed: fixes, QoL that
   leaves difficulty and story alone, and visuals; no `content`, no rebalancing.
2. **Gather candidates** from the game's modding wiki or community guide for the pinned patch,
   Nexus's most-endorsed and recently updated (see [`sources.md`](sources.md)), and what the
   list already holds. Performance advice reads the hardware live: `lscpu | grep 'Model name'`,
   `lspci | grep -iE 'vga|3d'`, `niri msg outputs` for resolution and refresh rate; a mod or
   setting that helps a weaker machine than this one is left out.
3. **Vet** every candidate through SKILL.md's step 2. Done when each one kept supports the
   pinned patch and has no reported breakage since it, each dropped one has its reason, and
   two kept mods never do the same job.
4. **Write it up** in `/home/hefker/nixos/docs/research/<game>-mods.md` (gitignored, kept for
   the next session) and show it in chat: kept mods grouped by type, each with one line on
   what it does, its `side`, its requirements, its supported patch and its unverified facts;
   then the dropped ones with reasons. Done when the user has said which to keep.
