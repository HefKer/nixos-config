# Minecraft (Fabric)

One repo per mod under `~/dev/minecraft`, started from `fabric-mod-template` there. Read the mod's
`AGENTS.md` and ADRs, which win over this file.

- **Binds**: register them with the game so its Controls screen and every keybind mod see them,
  **unbound** unless they reach the ladder's last rung.
- **Settings**: a file in `config/`, one section per feature (bonkStickMC's ADR 0001). A screen, when
  the mod earns one, goes through Mod Menu and a settings library.
- **Side**: say whether the client, the server or both need it, and what a player without it sees.
- **Breaking**: the Minecraft version is pinned per release, so an update means a port. State the
  versions in the mod's metadata as played.
- **Tests**: JUnit for rules that need no game. Fabric game tests on a headless server are the
  stand-in, as in echoStorage's `src/gametest`.
- **Publishing**: Modrinth.
