# kanata

The [kanata](https://github.com/jtroo/kanata) keymap shared by every keyboard I
use. It isn't in the link set: the flake's kanata services read
[`keymap.kbd`](keymap.kbd) straight from here, and each instance's `defcfg`
(devices, port) is generated there and `include`s this file. `Fn2+\` live-reloads
it.

## Wooting settings

The Wooting's analog settings stay in its firmware ([ADR-0005](https://github.com/HefKer/nixos-config/blob/main/docs/adr/0005-remapper-owns-digital-keyboard-features.md))
but decide when kanata sees a key go down and up, so misfire hunting starts here.

- **Actuation point:** 2.5 mm, so a key goes down later in its travel.
- **Rapid trigger:** sensitive (lifts register immediately) on every key; the
  exact value isn't recorded yet. Target for the home-row mods `a s d f j k l ;`:
  0.3–0.5 mm, so a slight lift mid-hold isn't a release and a new press. Once
  it's set in Wootility, write both values here and re-run `kanata-typetest`.
- **Thumb keys:** the 60HE v2's split spacebar sends Space from both halves
  and nothing from the key between them, so in Wootility, in every profile,
  the middle key is remapped to **F23** and right space to **F24**: the only
  remap kept in its firmware, since only the firmware can tell the keys apart.
  `keymap.kbd` decides what they do; no other keyboard sends them.

Short windows make a key nested inside a mod's hold common, and a lift can
become a tap; [`tests/lift.sim`](tests/lift.sim) pins what kanata does then.
`kanata-test --fuzz` reports a `wooting` profile beside the laptop's, its hold
times a guess until the real windows are measured.

## Debugging

- Each instance's TCP port is its `port` in the root
  `modules/roles/workstation/input.nix`:
  `echo '{"RequestCurrentLayerName":{}}' | timeout 2 nc 127.0.0.1 <port>` prints
  its current layer.
- Logs: `journalctl -u kanata-other` (or `-u kanata-wooting`).
- `kanata-test` runs the main checkout's keymap; `--keymap <absolute dir>` tests
  another (a worktree's); a relative path fails to parse.

## Worth stealing

- <a id="home-row-mods"></a>**Home-row mods that don't misfire while typing.**
  An opposite-hand key resolves on its release rather than its press, so a fast
  roll like `f`→`o` in "for" stays lowercase. A same-hand mod waits instead of
  forcing a tap, so `a`+`f` still chords. Tapping a key and then holding it within
  200 ms holds the letter itself, which keeps key repeat for `j`/`k` in vim. The
  whole block is marked so it can be deleted in one go.
  [`keymap.kbd`](keymap.kbd) ·
  [3bbffcf](https://github.com/HefKer/dots/commit/3bbffcf),
  [a216e73](https://github.com/HefKer/dots/commit/a216e73)
- <a id="tests"></a>**Regression tests for the keymap.** [`tests/`](tests/)
  holds the cases that `kanata-test` (in the flake) runs, like typing a
  word at a given WPM and hold time and checking the output, so a timing change can't silently bring back
  an old misfire. [9335bd4](https://github.com/HefKer/dots/commit/9335bd4)
- <a id="caps"></a>**Caps Lock as Esc on tap and a function layer on hold.**
  [d608f70](https://github.com/HefKer/dots/commit/d608f70)
- <a id="space-layer"></a>**Space as a vim-shaped navigation layer on hold,
  for apps without vim keys.** `hjkl` are arrows, `d`/`f` are plain Ctrl and Shift
  (word motions, selection), and the left hand has vim-lettered macros: `a`
  opens a line, `x` deletes it, `e` changes a word, `y` yanks the line, and with
  `f` held each gives its capital (`O`, `D`, `C`). Backspace, Delete and Enter
  sit under the right hand, and `s` is Esc. Space pressed mid-word stays Space, and tapping it
  then holding it repeats Space. [`keymap.kbd`](keymap.kbd)
- <a id="passthrough"></a>**A passthrough layer for games.** It drops the
  tap-hold delays (the Wooting's [thumb keys](#thumb-keys) aside) so key
  timing is exact. A watcher switches to it automatically, and both shifts +
  Esc toggle it by hand. Caps still holds Fn1 there, minus its bottom row, so a
  pinky slipping onto Caps can't screenshot, press Enter or mute the mic.
  Caps+Space there sends Pause, meant as the one key for a mod menu in any game;
  in Palworld it opens a [popup](../niri/README.md#game-mod-menu).
  [d608f70](https://github.com/HefKer/dots/commit/d608f70),
  [e3891cf](https://github.com/HefKer/dots/commit/e3891cf)
- <a id="game-layer"></a>**A game layer with arrows on the right modifiers.**
  Stock keys with no tap-hold (the Wooting's [thumb keys](#thumb-keys) aside),
  plus arrows on `/`, right Alt, Super, Menu and Ctrl, for games that want
  both WASD and arrows. The same watcher switches to
  it while a Steam game has focus, and passthrough stays for osu.
  [`keymap.kbd`](keymap.kbd)
- <a id="stardew-layer"></a>**A per-game layer: Stardew Valley's animation
  cancel on Space.** The game layer, with Space pressing Right Shift, Delete
  and R together, so one tool does all remapping instead of xremap beside
  kanata. The watcher picks it by the game's app id. [`keymap.kbd`](keymap.kbd)
- <a id="thumb-keys"></a>**A split spacebar's spare thumb keys as a
  Symbol layer and a palette key.** The firmware gives the right space and the
  key between the halves keycodes of their own (F24, F23), and kanata does the
  rest. Right space taps Backspace, and held puts `` ` ~ \ | `` and `{ [ ] }`
  under `q w e r` and `a s d f`; every other key in the layer does nothing, so
  a misjudged hold types no letter. The middle key taps F16, which niri binds
  to the shell launcher with `g ` typed, and held is Fn1 as soon as another key
  goes down. [`keymap.kbd`](keymap.kbd)
- <a id="viewer"></a>**An on-screen keymap viewer.** `Mod+/` in niri toggles a
  [keymap-drawer](https://github.com/caksoylar/keymap-drawer) render of the layers.
  [`keymap-drawer.yaml`](keymap-drawer.yaml) supplies legends for the aliases its
  parser can't read. On a host with the Wooting it draws the split spacebar,
  so the thumb keys' layers show; the drawing's widths follow Wooting's note that
  the halves take a stock set's Shifts. While it's open it follows kanata's
  layer over its TCP server, so holding Caps or Space shows that layer and
  letting go snaps back. [`pkgs/kanata-keymap/`](../../pkgs/kanata-keymap/) ·
  [58ba1b1](https://github.com/HefKer/dots/commit/58ba1b1)
