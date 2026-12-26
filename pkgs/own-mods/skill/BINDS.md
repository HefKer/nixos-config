# Binds

Mods add more triggers than anyone remembers. These rules hold for an own mod and for choosing or
rebinding an installed one.

## The ladder

Take the first rung that does the job:

1. **No bind.** It acts by itself: Cage Walk-In just lets the player through.
2. **In context.** A button in the program's own menu, or a modifier on the control already used
   there: Shift+click on a recipe hides it.
3. **The mod menu**, for settings, toggles and anything rare. A **command** instead when the action
   takes an argument (`/volume alice 80`) or is for setup and debugging, and only where the program
   has a chat or console the user already uses.
4. **A bind of its own**, for something done many times a session, mid-action. Say in the hand-back
   why the rungs above don't do. It is an option, checked against the program's binds and the
   installed mods'.

Only rungs 2 and 4 may hold something needed mid-action.

## Mod menu and quick panel

| | **Mod menu** | **Quick panel** |
|---|---|---|
| Holds | mod actions, settings, toggles | the game's own actions or items |
| Used | rarely | constantly, mid-action |
| Picked by | name, with search | position |
| Opens with | the leader | its own bind |

A game gets at most one quick panel, and only when all three hold: the game's own route takes
several steps or stops play; the user uses more things than it has direct keys for; the user picks
what is on it. Sons of the Forest passes (slow 3D backpack, many items: HotkeyGUI). A game with a
decent hotbar or wheel doesn't. One mod may provide both, on separate pages.

## The leader

**Caps+Space** in every game, which kanata sends as **Pause**; Vesktop has its own, in
QuickActions. The menu behind it is the best one the game has: WayTooManyBinds for Minecraft
(1.21.11 and up), undecided for Palworld (HefKer/nixos-issues#512), else a `wlr-which-key` popup
that sends the mod's combo. In a game with active anti-cheat, no menu
sends keys.

An action behind the menu can sit on any awkward combo that clashes with nothing.

No menu is behind the leader until HefKer/nixos-issues#512 closes; the per-game bind list that will feed
the menu is #513. Until then a rung 3 action gets a free combo and a row in the game's cheat sheet.
