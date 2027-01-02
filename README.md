# nixos-config

The [NixOS](https://nixos.org/) flake behind my two machines, `desktop` and
`lenovo`: [niri] + [DankMaterialShell], [kanata] on every keyboard, and
[herdr] for coding agents. The application configs themselves live in
[`dots/`](dots/), hand-edited and linked into place rather than built; its
[README](dots/README.md) indexes them, each package with a Worth stealing list of its own.

[niri]: https://github.com/YaLTeR/niri
[DankMaterialShell]: https://github.com/AvengeMedia/DankMaterialShell
[kanata]: https://github.com/jtroo/kanata
[herdr]: https://herdr.dev

Feel free to take whatever's useful. The **Worth stealing** list below has one
entry per feature, linked to the file it lives in and the commit that added it.
The commit message says why it's built that way.

## Highlights

- **[`same-system`][same-system]**: proves a refactor changes nothing any host
  builds
- **[Dotfiles as out-of-store symlinks][dotfiles-links]**: edit in place with
  no rebuild, with [a flake check][dotfiles-check] that each host gets exactly
  the links it should
- **[kanata misfire tooling][kanata-misfires]**: flag a home-row-mod misfire
  from a bind, then replay and fuzz the keymap in kanata's own simulator
- **[Reboot-required warning][reboot-required]**: says when the kernel or
  initrd changed under you, at switch time and as a notification
- **[herdr plugins from Nix][herdr-plugins]**: packaged plugins merged into a
  registry herdr rewrites itself

[same-system]: #same-system
[dotfiles-links]: #dotfiles-links
[dotfiles-check]: #dotfiles-check
[kanata-misfires]: #kanata-misfires
[reboot-required]: #reboot-required
[herdr-plugins]: #herdr-plugins

## Worth stealing

Each entry is self-contained enough to copy on its own. Its links point to the
file as it is now and to the commit that added it, which explains why. Options
sit under my `custom.*` namespace; see [How it fits
together](#how-it-fits-together) for what that means when you copy one.

### Repo tooling

- <a id="same-system"></a>**Prove a refactor is a no-op.** `scripts/same-system
  [base] [rev]` evaluates every host at both revisions and reports each as
  identical, a reorder (same sorted package and group lists) or different.
  [`scripts/same-system`](scripts/same-system) ·
  [5b35dde](https://github.com/HefKer/nixos-config/commit/5b35dde),
  [db8c9e8](https://github.com/HefKer/nixos-config/commit/db8c9e8)
- <a id="convention-checks"></a>**Conventions as flake checks.** Grep-based
  checks fail `nix flake check` when a `custom.*` switch is set outside a host
  file, a host file declares options, a role file other than `default.nix`
  declares a switch, a literal duplicates `lib/consts.nix`,
  a comment runs past one line, or a curl header argument expands a variable,
  which would put a key in the process list. [`checks/default.nix`](checks/default.nix) ·
  [81de6a9](https://github.com/HefKer/nixos-config/commit/81de6a9),
  [75cefaa](https://github.com/HefKer/nixos-config/commit/75cefaa)
- <a id="pre-commit"></a>**Pre-commit on the staged files only.** The hook
  exports the index with `git checkout-index` and builds the checks from that,
  so an unstaged edit (yours, or another agent's in the same tree) can't pass
  or fail the commit. [`.githooks/pre-commit`](.githooks/pre-commit) ·
  [1b6af37](https://github.com/HefKer/nixos-config/commit/1b6af37),
  [06a77f1](https://github.com/HefKer/nixos-config/commit/06a77f1)
- <a id="link-drift"></a>**Catch link collisions before a switch.** With
  `backupFileExtension` unset, a real file where Home Manager wants a link
  aborts activation. `scripts/link-drift [host]` evaluates the host's
  `home.file` targets and lists any in `$HOME` that aren't Home Manager's
  links. [`scripts/link-drift`](scripts/link-drift)
- <a id="fhs-smoke"></a>**Catch broken FHS sandboxes before a switch.** A
  nixpkgs bump can change the `/etc` that `buildFHSEnv` builds, so that an
  app's own bubblewrap arguments no longer apply and it dies before it logs
  anything. `scripts/fhs-smoke [host]` builds the host, then starts every
  bubblewrap launcher in its closure with a checker in place of the app. It
  prints any `bwrap:` error, and any library `ldd` can't resolve in the new
  build that resolves for the same app on the running system.
  [`scripts/fhs-smoke`](scripts/fhs-smoke)
- <a id="etc-file"></a>**Read a generated `/etc` file before you switch.**
  `scripts/etc-file <path> [host]` builds the host's toplevel from the working
  tree and prints `<path>` from its `/etc`, so you see the `nix.conf` or unit a
  switch would install. [`scripts/etc-file`](scripts/etc-file)
- <a id="on-lenovo"></a>**Run bash on a host whose login shell is fish.**
  `ssh host '<bash>'` hands the snippet to fish, which rejects bash syntax.
  `scripts/on-lenovo` pipes the snippet or stdin script to `bash -s` there,
  passing output and exit code back, after a time-bounded probe that fails
  fast with a hint when Tailscale SSH's check or a down host blocks it.
  [`scripts/on-lenovo`](scripts/on-lenovo)
- <a id="flake-update-check"></a>**Try the lock bump before you switch.** A
  weekly user timer bumps `flake.lock` in a throwaway worktree of `main`, runs
  `nix flake check` and builds every host, then writes a report of each
  input's old and new rev, each step's result and every distinct deprecation
  warning, and toasts the outcome. The bumped lock waits on a local
  `flake-update` branch to merge. `flake-update-check [input...]` runs it by
  hand. [`pkgs/flake-update-check/`](pkgs/flake-update-check/),
  [`hosts/desktop/flake-update-check.nix`](hosts/desktop/flake-update-check.nix)

### Dotfile links

- <a id="dotfiles-links"></a>**Out-of-store symlinks with host layers.**
  Entries like `"mpv/.config/mpv"` link to `~/.config/mpv` from the dotfiles
  root, so edits apply without a rebuild. A shared layer plus a per-host one
  gives each machine its own file at one canonical name (`niri-host.kdl`).
  [`homes/modules/dotfiles.nix`](homes/modules/dotfiles.nix) ·
  [3c4de7a](https://github.com/HefKer/nixos-config/commit/3c4de7a),
  [bc28c66](https://github.com/HefKer/nixos-config/commit/bc28c66)
- <a id="dotfiles-check"></a>**Check the link set home-manager actually
  produces.** Each host's `home.file` is compared to an expected list, and
  every link must point outside the store at a source that exists in `dots/`,
  so a swapped host variant, a forgotten entry or a renamed dotfile fails the
  flake check.
  [`checks/default.nix`](checks/default.nix) ·
  [af5d3d4](https://github.com/HefKer/nixos-config/commit/af5d3d4),
  [895f32f](https://github.com/HefKer/nixos-config/commit/895f32f)
- <a id="no-backups"></a>**Fail on collisions instead of hiding them.** No
  `backupFileExtension`, so a file in the way of a link aborts activation
  rather than turning into a forgotten `.hm-bak`.
  [`modules/core/home-manager.nix`](modules/core/home-manager.nix) ·
  [a1619fc](https://github.com/HefKer/nixos-config/commit/a1619fc)

### Keyboard (kanata)

- <a id="kanata-instances"></a>**One kanata per keyboard, keymap from
  dotfiles.** Two instances share one `keymap.kbd` read from `$HOME` through a
  read-only bind, so live-reload works without a rebuild. They wait for udev's
  coldplug and restart on failure, and a polkit rule lets a bind restart them
  without a password.
  [`modules/roles/workstation/input.nix`](modules/roles/workstation/input.nix) ·
  [c5c429b](https://github.com/HefKer/nixos-config/commit/c5c429b),
  [31150ef](https://github.com/HefKer/nixos-config/commit/31150ef),
  [f11861b](https://github.com/HefKer/nixos-config/commit/f11861b)
- <a id="kanata-misfires"></a>**Catch and test home-row-mod misfires.**
  `kanata-flag` asks through fuzzel what you meant and what came out, and logs
  it with each instance's layer and the keymap's git rev. `kanata-test` replays
  `.sim` cases, or fuzzes word lists as fast rolls, in a simulator built from
  the same kanata the service runs. The fuzz holds keys for a laptop's
  durations and a rapid-trigger keyboard's shorter ones, side by side.
  [`pkgs/kanata-misfires/`](pkgs/kanata-misfires/),
  [`pkgs/kanata-sim/`](pkgs/kanata-sim/) ·
  [2b71808](https://github.com/HefKer/nixos-config/commit/2b71808),
  [7cbf756](https://github.com/HefKer/nixos-config/commit/7cbf756)
- <a id="kanata-keymap"></a>**A searchable keymap viewer that redraws itself.** A path
  unit watches `keymap.kbd` and redraws it with keymap-drawer, and a bind toggles
  it as a quickshell overlay on the focused screen, up in ~130 ms and gone on
  close, so nothing idles between uses: number keys switch layers, and `/`
  finds every key for a legend or alias on every layer. It's colored with DMS's
  matugen palette and follows theme and keymap changes live.
  [`homes/modules/kanata-keymap.nix`](homes/modules/kanata-keymap.nix),
  [`pkgs/kanata-keymap/`](pkgs/kanata-keymap/) ·
  [ad8ab11](https://github.com/HefKer/nixos-config/commit/ad8ab11)
- <a id="osu-passthrough"></a>**A keyboard layer per focused game.** A user
  service follows niri's event stream and switches every kanata instance over
  TCP to the layer an app-id regex maps it to, passthrough for osu! and a game
  layer for Steam games, restoring the previous layer after.
  [`homes/modules/game-focus-watcher.nix`](homes/modules/game-focus-watcher.nix),
  [`pkgs/game-focus-watcher/`](pkgs/game-focus-watcher/) ·
  [22545a7](https://github.com/HefKer/nixos-config/commit/22545a7)

### Coding agents

- <a id="herdr-plugins"></a>**herdr plugins packaged in Nix.** Plugins are
  built into the store and merged into herdr's `plugins.json` at activation,
  since herdr rewrites that file itself. The merge validates every entry first,
  because one bad entry makes herdr drop them all.
  [`homes/modules/herdr-plugins.nix`](homes/modules/herdr-plugins.nix),
  [`pkgs/herdr-plugins-sync/`](pkgs/herdr-plugins-sync/) ·
  [df23f3c](https://github.com/HefKer/nixos-config/commit/df23f3c)
- <a id="herdr-boot-restore"></a>**A reboot costs a herdr session nothing.** On
  the first attach after a server start, once herdr has resumed its agents,
  herdr-resurrect relaunches what each pane ran, with per-label and per-program
  commands from its settings. herdr has no attach event, so a startup hook
  watches the server log for the first client, and holds autosave off until
  then so the bare shells never overwrite the snapshot.
  [`pkgs/herdr-resurrect/boot-restore.js`](pkgs/herdr-resurrect/boot-restore.js)
- <a id="herdr-short-tabs"></a>**Short herdr tab labels, full titles in goto.**
  A patch to herdr-auto-title makes its length setting bound only tab titles,
  cut back to a word boundary and with the tab's position added on top, so a
  12-column cap fits many tabs to a row. A local model can name a Claude tab
  instead, in a word or two from its title and latest prompts, asked off the
  poll loop and falling back to the cut title. Pane labels, which herdr's goto
  panel lists, keep the whole title while icons and pane IDs are off. A tab
  named by hand keeps its name, with its position kept current in front.
  [`pkgs/herdr-auto-title/tab-labels.patch`](pkgs/herdr-auto-title/tab-labels.patch)
- <a id="attention"></a>**One bind to whatever needs you most.** `attention
  next` jumps to the top of a queue ranked in fixed bands: Urgent, blocked
  agent, Reply soon, finished agent, Later, oldest first within each. Agent
  items are read live from every herdr session, so a restart leaves none
  stale, and a Claude whose turn ended with subagents or background shells
  still running counts as working. A finished agent watched for 5 s turns
  seen: it stays reachable behind the unseen ones, out of the bar's count,
  until prompted or closed; pressing the bind on the one you're watching
  sends it behind its peers, so repeats cycle through everything open.
  Discord and phone notifications are banded by rules, then by TypeSafe's
  Jev from a few yes/no judgments that a truth table in code combines. A
  burst from one channel, group chat or direct message is one item with a
  count, in the highest band any of its messages earned, so one press gets
  past it. A shell command that ran 30 s or more and ended
  while its pane was out of view joins the finished agents, failures first,
  and the bind lands on its pane; fish's postexec hook makes no call at all
  for a short one. [`pkgs/attention/`](pkgs/attention/)
- <a id="stale-tabs"></a>**Finished herdr tabs close themselves, resumably.**
  A tab whose Claude is done and seen, untouched for 3 days, with nothing
  else alive in it (an idle shell, or an nvim with no unsaved buffers) gets a
  `⌫` in its tab bar label for a day, then closes. Its notification stays in
  the notification center and resumes the Claude session in a new tab. The
  mark is a rename herdr-auto-title takes as manual, so it holds, and clearing
  it hands the tab back. [`pkgs/attention/attention/stale.py`](pkgs/attention/attention/stale.py)
- <a id="herdr-resurrect"></a>**herdr-resurrect without node on herdr's PATH.**
  The Node plugin runs from the store with node, bash, fzf and jq patched to
  store paths, and with its `agentResume` off it leaves agent panes to herdr's
  own resume rather than starting a fresh agent in them. A program running from
  the store, like a wrapped nvim, relaunches by name instead of by its
  wrapper's unquoted arguments and a store path a GC can remove.
  [`pkgs/herdr-resurrect/`](pkgs/herdr-resurrect/)
- <a id="herdr-server"></a>**herdr servers that don't inherit an SSH login.**
  Panes inherit the server's environment, so a server first started over SSH
  leaves every pane without `WAYLAND_DISPLAY` and with `SSH_CONNECTION`, and
  Claude Code refuses to paste images in them. A `herdr` wrapper starts each
  session's server as a `herdr-server@<session>` user unit when attaching,
  giving it the user manager's graphical environment; a switch leaves running
  servers alone. [`homes/modules/herdr-server.nix`](homes/modules/herdr-server.nix)
- <a id="collie-service"></a>**Collie's bridge as a Home Manager service.**
  `collie start` writes a unit pinned to one store path, so it kept running
  the old version after every upgrade. This one follows the package and finds
  the tailnet hosts from `tailscale status` at each start.
  [`homes/modules/collie.nix`](homes/modules/collie.nix)
- <a id="agents-slice"></a>**Agents yield the CPU to the desktop.** Claude
  sessions start in a user `agents.slice` with a low CPU weight and a memory
  ceiling, so a batch of agents can't stall the apps you're using; systemd-oomd
  kills a thrashing session's scope (it `--resume`s) rather than letting the
  desktop freeze. nix-daemon builds run at idle CPU and IO priority in a slice
  of their own for the same reason.
  [`modules/roles/workstation/development/agents.nix`](modules/roles/workstation/development/agents.nix),
  [`modules/roles/workstation/build-priority.nix`](modules/roles/workstation/build-priority.nix)
- <a id="claude-second-account"></a>**A second Claude Code account sharing
  your setup.** Links the read-only pieces into a second config dir: skills
  and agents from `~/.claude`, commands, keybindings and `CLAUDE.md` straight
  from the dotfiles root, leaving everything Claude writes per-account.
  [`homes/modules/claude-hulio.nix`](homes/modules/claude-hulio.nix) ·
  [35bca13](https://github.com/HefKer/nixos-config/commit/35bca13)
- <a id="phone-adb"></a>**Agents on your Android phone, no root.** `phone-connect`
  finds the phone as the tailnet's online Android peer, or, when another VPN
  holds the phone's one VPN slot, at the Wi-Fi address it last saw, port-scanned
  only if the neighbour table shows the phone's MAC there; rediscovers Wireless Debugging's
  random port with a port scan when it changes, pins adb to 5555 until the
  next reboot, drops stale adb entries so plain `adb` targets the phone, and prints the serial. A bundled `phone`
  skill gives agents the toolbox and which actions need a yes first.
  [`pkgs/phone/`](pkgs/phone/)
- <a id="phone-adb-boot"></a>**Wireless Debugging that comes back after a reboot.**
  Android 17 restarts it by itself on rejoining a trusted Wi-Fi, so only a
  reboot can leave the setting reading 1 with nothing listening. A Tasker
  profile on the home Wi-Fi writes `adb_wifi_enabled` 0 then 1 (Custom
  Setting, `WRITE_SECURE_SETTINGS` granted once over adb) once per boot,
  told by clock minus uptime being newer than the boot it last handled: the
  toggle restarts adbd, so doing it on every reconnect would drop live
  sessions.
  [`phone/automations/adb.prj.xml`](phone/automations/adb.prj.xml)
- <a id="phone-journal"></a>**Undo for an agent's phone changes.** `phone-set
  {global,secure,system} <key> <value|--delete>` reads the old value, applies
  the change over adb, reads it back and appends both to a journal, so a
  change can be reverted after the session that made it is gone. The `phone`
  skill tells agents to change settings no other way.
  [`pkgs/phone/phone-set.sh`](pkgs/phone/phone-set.sh)
- <a id="phone-baseline"></a>**A settings baseline for an unrooted phone.** The
  settings worth holding are Nix data, each an exact value or a list of entries
  a comma list must contain (the phone keeps writing its own). `phone-baseline
  --check` prints what drifted and runs as a [health](#health) probe;
  `phone-baseline` reapplies it through the journaling `phone-set`.
  [`phone/baseline/default.nix`](phone/baseline/default.nix) ·
  [`pkgs/phone/phone-baseline.sh`](pkgs/phone/phone-baseline.sh)
- <a id="phone-automations"></a>**Phone automations run from a host.** A
  [health](#health) probe reports once no script has reached the phone over
  adb for a day, counted from the first miss, which also catches the other
  automations failing silently. A 30-minute timer copies Samsung's
  `settings_change_history` (the last 10 settings changed by hand) into a
  local TSV before it rolls over.
  [`homes/modules/phone/`](homes/modules/phone/)
- <a id="phone-context"></a>**The phone tells a host where it is.** A Tasker
  project posts power, home Wi-Fi and Do Not Disturb to a host over the tailnet
  on every change and every 15 minutes. A systemd socket unit bound to the
  tailnet address hands each post to a shell script, which accepts it only from
  the tailnet's Android peer (`tailscale whois`) and only as fixed keys and
  values. When another VPN holds the phone's one VPN slot, the phone falls back
  to the host's LAN address, where a second socket accepts a post only with a
  sops-held Bearer token, compared in constant time. `phone-context place` then
  prints `home`, `away`, or `unknown` once the phone has been silent too long.
  [`pkgs/phone/phone-context.sh`](pkgs/phone/phone-context.sh) ·
  [`homes/modules/phone/default.nix`](homes/modules/phone/default.nix) ·
  [`phone/automations/context.prj.xml`](phone/automations/context.prj.xml)
- <a id="phone-termux-scripts"></a>**Tasker holds the trigger, git holds the logic.**
  Phone-side automation logic is shell in `phone/termux/`, shellchecked and
  tested by `nix flake check`. A switch mirrors it into a folder Syncthing
  already carries to the phone, and `run.sh`, the one executable the
  Termux:Tasker plugin is pointed at, installs the scripts into
  `~/.termux/tasker` on each call and runs one by name with its data on stdin,
  so no text handed to Tasker is ever run.
  [`phone/termux/`](phone/termux/)
- <a id="phone-capture"></a>**Phone quick capture into a synced notes inbox.** A
  Tasker project: share text or a link from any app, or tap a Quick Settings
  tile and type, and it lands as one new markdown file in a Syncthing folder's
  inbox, never an append, so the phone can't make sync-conflict copies. A
  failed write keeps the text in a notification.
  [`phone/automations/capture.prj.xml`](phone/automations/capture.prj.xml)
- <a id="phone-tasker"></a>**Leaving home without a geofence.** A Tasker
  profile treats three minutes off the home Wi-Fi as leaving: it sets vibrate
  and mutes the speaker, leaves headphones alone, and puts both back on
  reconnect. The SSID is a Tasker variable set by an `am broadcast`, so the
  export names no network. Written as XML on the desktop and imported over adb.
  [`phone/automations/away.prj.xml`](phone/automations/away.prj.xml)
- <a id="package-skills"></a>**Skills bundled with packages.** Linking
  `/share/skills` into the system profile gives skills that ship with packages
  (like hunk's) a path that survives upgrades.
  [`modules/roles/workstation/development/packages.nix`](modules/roles/workstation/development/packages.nix) ·
  [2f0f5eb](https://github.com/HefKer/nixos-config/commit/2f0f5eb)
- <a id="new-software"></a>**Agents decide where new software goes.** A
  bundled `new-software` skill applies one rule (its own project, a package in
  this flake, or a single-file script in the dotfiles), says which in one line,
  and wires it there: `nix flake new -t` from this flake's `python`, `rust` or
  `bare` templates for a project, the link and its check for a script, and the
  moves for when one outgrows its place. A flake check builds every template.
  [`pkgs/new-software/`](pkgs/new-software/), [`templates/`](templates/)
- <a id="hunk-extensions"></a>**Pinned, patched hunk extensions.** Fetches an
  extension at a commit, patches it, and places `installed/` as one store
  directory, since hunk skips symlinked extension folders.
  [`homes/modules/hunk-extensions.nix`](homes/modules/hunk-extensions.nix) ·
  [0baa182](https://github.com/HefKer/nixos-config/commit/0baa182)
- <a id="local-models"></a>**Local models behind one port, with the files
  kept out of the store.** llama-swap starts llama.cpp's Vulkan `llama-server`
  on demand: the two large models swap with each other, while a 4B utility
  model and a CPU embedder stay loaded beside whichever is in. The GGUFs are
  declared once, with repo, file and sha256; the service config and
  `local-models pull` (resumable, hash-checked) are both generated from that
  list, so nothing downloads at build or activation time.
  [`modules/roles/workstation/local-ai/serving.nix`](modules/roles/workstation/local-ai/serving.nix),
  [`pkgs/local-models/`](pkgs/local-models/)
- <a id="tool-call-check"></a>**Count a local model's broken tool calls.**
  `tool-call-check [model...]` sends a checked-in script of 20 tool-calling
  turns (single, nested, parallel, none wanted, after a tool result, long
  arguments) to llama-swap at temperature 0 with a fixed seed, and prints per
  model how many came back correct, wrong, malformed against the schema,
  leaked into `content` as call syntax or Harmony tokens, or called when no
  call was wanted, beside the llama.cpp build. Its port and default models
  come from the serving module's model set.
  [`pkgs/tool-call-check/`](pkgs/tool-call-check/)

### Desktop

- <a id="reboot-required"></a>**Know when to reboot.** Compares the kernel,
  initrd and kernel modules against `/run/booted-system`, printing a warning
  during the switch and, through the [health](#health) probes, notifying
  after each switch.
  [`pkgs/reboot-required/`](pkgs/reboot-required/),
  [`modules/core/reboot-required.nix`](modules/core/reboot-required.nix) ·
  [0891279](https://github.com/HefKer/nixos-config/commit/0891279)
- <a id="rebuild-notify"></a>**Notify when a rebuild finishes.** A
  high-priority `nixos-rebuild` wrapper runs the real one, then sends a
  notification with the action, duration and, on failure, the exit code,
  reaching the invoking user's session bus even under `sudo`.
  [`modules/roles/workstation/rebuild-notify.nix`](modules/roles/workstation/rebuild-notify.nix)
- <a id="build-failed"></a>**Hand a failed build to Claude.** `nrs`, `nrb`,
  `nfu` and the weekly flake check log what they print; a failure's
  notification has an "Ask Claude" button that opens a new Claude Code session
  in the desktop app through its `claude://code/new` link, the prompt filled in
  with the first error and the log's path, for you to send.
  [`dots/scripts/build-failed`](dots/scripts/build-failed),
  [`dots/scripts/rebuild`](dots/scripts/rebuild)
- <a id="prebuild"></a>**Build the system before you ask for it.** A commit
  or merge on `main` builds that commit in the background, as you, a newer one
  replacing it, so a rebuild finds its evaluation cached and its paths in the
  store. `nixos-rebuild --sudo` then needs root only to activate; a launcher
  entry opens a terminal straight at the password, then hides it on another
  niri workspace until the rebuild is done.
  [`scripts/prebuild`](scripts/prebuild),
  [`.githooks/post-commit`](.githooks/post-commit),
  [`dots/scripts/rebuild`](dots/scripts/rebuild)
- <a id="stale-apps"></a>**Know which apps to restart.** After a rebuild,
  scans your processes' executables and
  command lines for store paths the new system no longer ships but whose
  package it still has under another hash, and notifies with their names and
  a button that opens [`restart-app`](#restart-app).
  `stale-apps` prints the list on demand.
  [`pkgs/stale-apps/`](pkgs/stale-apps/),
  [`modules/roles/workstation/stale-apps-notify.nix`](modules/roles/workstation/stale-apps-notify.nix)
- <a id="restart-app"></a>**Restart an app from a menu.** `restart-app` lists
  the open apps in fuzzel, outdated ones first, asks the pick to quit, waits
  until it is gone and starts the current build. Its Audio entry restarts
  PipeWire and kills each Chromium and Electron app's audio helper, which
  otherwise never reconnects, so most apps get sound back without a restart.
  [`pkgs/restart-app/`](pkgs/restart-app/)
- <a id="audio-pending"></a>**Rebuild without losing sound.** A switch leaves
  PipeWire running; `audio-pending` says when the running one lacks a new
  version or new settings, comparing a stamp written at its start, and a
  [health](#health) probe repeats that until you restart it.
  [`pkgs/audio-pending/`](pkgs/audio-pending/),
  [`modules/roles/workstation/audio.nix`](modules/roles/workstation/audio.nix)
- <a id="health"></a>**Probes for silent breakage.** A daily user timer, and
  every home-manager switch, runs each `custom.health.probes.<name>` script
  into `~/.local/state/health/findings`, notifying only for findings the last
  run didn't have. Probes cover link drift, Syncthing conflict files, unseen
  peers and folder errors, failed units, a pending reboot, low disk space,
  an old nixpkgs, SMART trouble (read from a root timer's file, NVMe media
  errors only once they rise past the count already accepted; the timer also
  leaves each drive's full `smartctl -j -a` report world-readable), firmware
  updates fwupd offers (from the metadata its own timer fetched, without root),
  build output untouched for a month, a pre-commit hook git can no longer
  find, and repos with uncommitted or unpushed work left idle. `health`
  re-runs them, and `health --greeting` prints a one-line count for a shell
  greeting.
  [`homes/modules/health.nix`](homes/modules/health.nix),
  [`pkgs/health/`](pkgs/health/),
  [`modules/roles/workstation/smart-status.nix`](modules/roles/workstation/smart-status.nix),
  [`modules/roles/workstation/firmware.nix`](modules/roles/workstation/firmware.nix)
- <a id="modifiers-up"></a>**Wait for held modifiers without the `input`
  group.** A socket-activated, sandboxed system service reads each keyboard's
  key state and answers only whether Ctrl, Alt, Shift and Super are all up;
  `modifiers-up` blocks on it. As voxtype's `pre_output_command`, it keeps
  dictation from typing under the Mod of the bind that stopped it, where each
  letter would fire a compositor bind, without letting every user process read
  every keystroke.
  [`pkgs/modifiers-up/`](pkgs/modifiers-up/),
  [`modules/roles/workstation/dictation.nix`](modules/roles/workstation/dictation.nix)
- <a id="summon"></a>**Summon an app from anywhere.** `summon <app-id>
  <command>` focuses the app's most recently focused window across workspaces
  and monitors, cycles through its others on repeats in the order the cycle
  began with, and launches it if none is open (without a command it only
  focuses, and toasts when no window exists); bound to niri's Mod+Alt keys.
  [`pkgs/summon/`](pkgs/summon/)
- <a id="repeat"></a>**A repeat key for the desktop, like vim's `.`.** Each
  repeatable action runs `repeat record CMD ARG...` when it completes, naming
  its own replay (a menu pick replays without the menu), and `repeat`, on
  niri's Mod+Period, runs it again. The record is a NUL-separated argv, so
  filenames with spaces or quotes replay exactly; a cancelled menu records
  nothing.
  [`pkgs/repeat/`](pkgs/repeat/)
- <a id="audio-pick"></a>**Pick audio outputs by ear.** `audio-pick` lists the
  hardware and network sinks in fuzzel, makes the pick the default and plays a
  chime on it, so you hear which device you landed on; it records the pick with
  [`repeat`](#repeat), so Mod+Period switches back to it without the menu.
  [`pkgs/audio-pick/`](pkgs/audio-pick/)
- <a id="yazi-picker"></a>**yazi as the system file picker.** Uses
  xdg-desktop-portal-termfilechooser on niri, with the environment variables
  that make unsandboxed GTK, Firefox and Qt apps actually use the portal.
  [`modules/roles/workstation/display.nix`](modules/roles/workstation/display.nix) ·
  [255b483](https://github.com/HefKer/nixos-config/commit/255b483)
- <a id="memes"></a>**A meme library with a picker.** `meme-add` saves a URL,
  file or the clipboard into `~/memes` (Tenor, Giphy and Klipy, via its API, as
  looping gifs), named by tags asked through fuzzel, with the source URL and the
  image's OCR text in hidden `.<file>.url` and `.<file>.txt` beside it; a
  picture already in the library, by perceptual hash, asks before saving twice. `meme-pick` shows thumbnails
  in fuzzel, searches tags and that text, and
  copies the pick as a file reference that Discord, Signal and WhatsApp accept;
  Shift+Enter also pastes it into the focused window; a pick over 20 MB goes as a
  shrunk copy that fits a Discord upload.
  `sound-add` and `sound-pick` do the same for sound clips, played into a
  PipeWire "Soundboard mic" that carries your voice too: a soundboard with no app;
  repeating a sound stacks it on what is playing, up to 5 at once.
  Shift+Enter in `sound-pick` pastes the clip as a file instead, an `.ogg` copy so
  Discord shows its player.
  `sound-volume CALL [YOU]` sets their volume in percent without a rebuild, as
  does a DMS bar widget in the dotfiles.
  [`pkgs/memes/`](pkgs/memes/) ·
  [`audio.nix`](modules/roles/workstation/audio.nix) ·
  [b50e756](https://github.com/HefKer/nixos-config/commit/b50e756)
- <a id="share-cast-target"></a>**Unattended screen sharing on niri.**
  `share-cast-target` waits for the GNOME portal's Share Screen dialog and
  picks niri's Dynamic Cast Target by keyboard (wtype), checking the dialog
  still has focus before every key, then aims it with the niri action it was
  given (`share-cast-target set-dynamic-cast-monitor DP-3`), so an app can go
  live hands-free and later `set-dynamic-cast-*` calls switch what's shown.
  [`pkgs/share-cast-target/`](pkgs/share-cast-target/)
- <a id="vencord-userplugins"></a>**Vencord userplugins built into Vesktop.**
  `pkgs/vencord-userplugins` copies plugin sources (here
  [VcPresets](https://github.com/HefKer/vc-presets): one-command Go Live
  presets, [QuickActions](https://github.com/HefKer/vc-actions): slash
  commands, hotkeys and a palette, and [VcShrink](https://github.com/HefKer/vc-shrink):
  attachments over Discord's upload limit shrunk with ffmpeg) into Vencord's `src/userplugins` and builds it, and
  Vesktop's `withSystemVencord` loads that instead of downloading Vencord.
  [`pkgs/vencord-userplugins/`](pkgs/vencord-userplugins/)
- <a id="window-pick"></a>**A picker over every open niri window.** `window-pick`
  lists all windows across workspaces and monitors in fuzzel, most recently
  focused first with their app icons, searchable by title or app-id, and
  focuses the pick. [`pkgs/window-pick/`](pkgs/window-pick/)
- <a id="smart-shot"></a>**Click a table, get a screenshot of just the
  table.** `smart-shot` captures every output before a one-click pick, then
  finds candidate rectangles around the click from long straight edges whose
  lines stop at the corners, so table cells and panel borders drop out and the
  crop is pixel-exact. TypeSafe's Jev judges each candidate, outlined in its
  surroundings, as one whole item or not, and the best one is copied; Jev's Box
  is the fallback. Every capture is kept, `smart-shot flag` labels the last one
  as a test case, and `smart-shot test` replays the cases and scores the
  overlap. [`pkgs/smart-shot/`](pkgs/smart-shot/)
- <a id="bind-palette"></a>**One search over every scope's binds.**
  `bind-palette` gathers niri's and DMS's binds (`dms keybinds show niri`),
  the desktop leader's wlr-which-key menu, qutebrowser's effective binds (from
  the cache its config writes on load), nvim's global maps, kanata's held layers
  and a hand-picked list of fish's binds, minus any fish no longer binds, into
  one fzf list in a floating WezTerm, each trigger beside its action, so searching
  "backspace" finds `Fn1+P`. Window-manager, shell and leader rows run; app
  rows copy their trigger. Binds already learned get out of the way: Alt+H
  hides the selected row and reloads the list in place, keeping the search,
  Alt+Shift+H lists the hidden rows to bring one back, and `~regex` lines in the ignore
  file hide whole families (`~^kanata\t`). `bind-palette list` prints the
  shown rows as TSV, `list --all` every row.
  [`pkgs/bind-palette/`](pkgs/bind-palette/)
- <a id="go-palette"></a>**Go to places from the shell's launcher.** A DMS
  launcher plugin puts destinations beside the apps in `Mod+Space`: hand-kept
  one-offs and project agents, then every qutebrowser quickmark and search
  engine, read from its config without running it. `yt cats` offers a YouTube
  search; plain text never becomes one. Going is focus-first: a quickmark
  lands on its open tab, and a project agent on its directory's latest Claude
  tab in its herdr session, with that session's WezTerm window raised, or a
  fresh Claude tab when there is none. The plugin only displays; `go-palette
  list` and `go-palette go ID` do the work, so the list loads in the
  background. [`pkgs/go-palette/`](pkgs/go-palette/),
  [`GoPaletteLauncher.qml`](dots/DankMaterialShell/.config/DankMaterialShell/plugins/goPalette/GoPaletteLauncher.qml)
- <a id="window-volume"></a>**Volume keys for the focused window.**
  `window-volume up|down|mute` finds the PipeWire streams of the app in niri's
  focused window, including browsers' and Electron's child processes, and steps
  or mutes only those, showing the new level in a DMS toast, which
  do-not-disturb leaves alone. A window playing nothing keeps the level as its
  held volume, and a user service watching `pw-dump --monitor` gives it to each
  stream the window starts, so a site can be turned down before it plays.
  [`pkgs/window-volume/`](pkgs/window-volume/),
  [`modules/roles/workstation/window-volume.nix`](modules/roles/workstation/window-volume.nix)
- <a id="notify-focus"></a>**Notification clicks focus the app, without
  letting any app steal focus.** DMS sends no xdg-activation token, so niri
  refuses an app's own focus request after a click unless it honors invalid
  serials for everyone. A user service watches the session bus instead: it
  ties each notification id to its `sender-pid`, and when its default action
  is invoked it focuses that pid's most recent niri window.
  [`homes/modules/notify-focus.nix`](homes/modules/notify-focus.nix),
  [`pkgs/notify-focus/`](pkgs/notify-focus/)
- <a id="call-overlay"></a>**A call window that follows you, on niri.**
  `call-overlay pin` floats the focused call window (Vesktop's Pop Out, a
  Teams meeting) small in the bottom-right corner. Niri has no sticky windows,
  so a user service reads its event stream and moves the window to every
  workspace that gets focus, on either monitor, without taking focus. Drag it
  elsewhere and it keeps that spot, scaled to the other monitor's shape. The app's
  own window shows the speakers, streams and buttons. `big` toggles it to 90%
  of the screen over your work, `hide` parks it on a spare workspace, and
  `focus` jumps to it and back. Adapted from
  [jpierre-7/nixos-config](https://github.com/jpierre-7/nixos-config).
  [`homes/modules/call-overlay.nix`](homes/modules/call-overlay.nix),
  [`pkgs/call-overlay/`](pkgs/call-overlay/)
- <a id="mic-watch"></a>**A toast when an app records a muted mic.** A
  user service watches `pw-dump --monitor` for capture streams linking to a
  real `Audio/Source`; if the source it links to (not necessarily the default)
  is muted, a DMS warn toast names the app, once per stream. Monitor captures
  link from a sink, so visualizers and screen recorders never trip it. The same
  watcher turns a [mic voice](#mic-voices) off when a new stream records the
  soundboard mic.
  [`pkgs/mic-watch/`](pkgs/mic-watch/),
  [`modules/roles/workstation/mic-watch.nix`](modules/roles/workstation/mic-watch.nix)
- <a id="muted-talk"></a>**A toast when you talk into a muted mic in a
  call.** A user service follows `pw-dump --monitor`; only while the default
  source is muted and a call app (Discord, a browser meeting, Webex, Teams)
  records a mic does it start a passive `pw-record` on the hardware source
  ahead of the mute (a UCM split source mutes in its own loopback, so the
  parent still carries the voice). About a second of speech-level input posts a
  DMS toast and blinks the bar's mic icon, once per stretch; coughs and typing
  decay away, and dictation is left alone.
  [`pkgs/muted-talk/`](pkgs/muted-talk/),
  [`modules/roles/workstation/muted-talk.nix`](modules/roles/workstation/muted-talk.nix),
  [`dots/DankMaterialShell/.config/DankMaterialShell/plugins/micStatus/`](dots/DankMaterialShell/.config/DankMaterialShell/plugins/micStatus/)
- <a id="mic-voices"></a>**A voice changer that never drops the call's
  stream.** Every voice (webcam, blown-out, pitch up/down, robot, radio) runs
  as a branch of the soundboard mic's PipeWire filter chain, built from
  LADSPA plugins in nixpkgs; a builtin `mixer` picks one by its gains, set
  with a single `pw-cli set-param`, so nothing relinks and the recording app
  hears no gap. A voice is one entry in a list. `mic-voice` toggles, picks in
  fuzzel (with an audition row to hear it yourself) and drives a DMS bar
  widget; a new app recording, or a new session, turns it back off with a
  toast, and soundboard sounds and the raw mic are never changed.
  [`pkgs/mic-voice/`](pkgs/mic-voice/),
  [`modules/roles/workstation/audio.nix`](modules/roles/workstation/audio.nix)
- <a id="voxtype-toast"></a>**A DMS toast that stays up while dictation
  records.** A user service follows `voxtype status --follow`; while it reads
  `recording` it re-posts a categorised DMS error toast every second, which DMS
  updates in place instead of letting it expire, and dismisses it on any other
  state, so stop, cancel and the duration cap all clear it. Each re-post checks
  the default source, so muting mid-take turns it into `Recording: MIC MUTED`
  within a second, and says when [calls can't hear you](#voxtype-call-mute);
  the `Mod+'` wrapper `voxtype-dictate` refuses to start a take at all while the
  mic is muted, so no silent take gets recorded.
  [`pkgs/voxtype-toast/`](pkgs/voxtype-toast/),
  [`pkgs/voxtype-dictate/`](pkgs/voxtype-dictate/),
  [`modules/roles/workstation/dictation.nix`](modules/roles/workstation/dictation.nix)
- <a id="voxtype-log"></a>**A 30-day log of raw dictations, for growing the
  fix-up list.** A user service follows voxtype's journal for its
  `Transcribed:` line, the text Whisper heard before `[text] replacements`,
  and appends it as JSON lines, with a `post_process` command's answer as
  `cleaned` when one runs, to a private file per day under
  `~/.local/state/voxtype/dictations/`, resuming from a saved journal cursor.
  Typing never waits on it. Each file's mtime is set to its last entry, so a
  user tmpfiles `m:30d` rule prunes by dictation date and reading the log
  doesn't extend it. An agent reads the log to propose replacements and prompt
  terms for consistent mishearings.
  [`pkgs/voxtype-log/`](pkgs/voxtype-log/),
  [`modules/roles/workstation/dictation.nix`](modules/roles/workstation/dictation.nix)
- <a id="voxtype-take-audio"></a>**The audio of every dictation, exactly as
  Whisper heard it.** A small patch to the nixpkgs voxtype writes each
  transcribed take's sample buffer, the one passed to Whisper, as a 16 kHz
  mono float WAV under `~/.local/state/voxtype/takes/` (mode 0600, on a
  blocking thread so typing never waits), and logs its path just before the
  `Transcribed:` line, which `voxtype-log` adds as the entry's `audio` field.
  Cancelled and empty takes leave nothing; a tmpfiles `m:30d` rule
  prunes them. `voxtype transcribe` on a file reproduces its logged text, so
  misheard takes become test cases for another model or prompt.
  [`pkgs/voxtype-take-audio/`](pkgs/voxtype-take-audio/),
  [`modules/roles/workstation/dictation.nix`](modules/roles/workstation/dictation.nix)
- <a id="voxtype-clipboard"></a>**Every dictation also on the clipboard, so
  text typed into the wrong window can be pasted where it belongs.** voxtype's
  `post_output_command` gets no text and also runs on cancels, so a small
  patch hands it the exact typed text, after replacements, in
  `$VOXTYPE_OUTPUT_TEXT`, on the run after typing alone. The hook copies it
  from the environment, so quotes and `$` survive verbatim, and
  cancelled, empty and spoken-command takes leave the clipboard alone.
  [`pkgs/voxtype-take-audio/post-output-text.patch`](pkgs/voxtype-take-audio/post-output-text.patch),
  [`pkgs/voxtype-clean/voxtype-clean.py`](pkgs/voxtype-clean/voxtype-clean.py),
  [`dots/voxtype/.config/voxtype/config.toml`](dots/voxtype/.config/voxtype/config.toml)
- <a id="voxtype-clean"></a>**A local model fixes misheard words before
  dictation is typed, and is distrusted.** voxtype's `[output.post_process]`
  sends each take to a 4B utility model behind llama-swap, with the Whisper
  prompt's vocabulary and the previous dictation as context, asking for
  word, punctuation and case fixes only. A guard keeps Whisper's text when
  the answer adds or drops words (stutters aside), replaces a word with one
  spelled nothing like it, or edits over 15% of the words; a model that is
  down, slow (2.5 s) or missing ends the same way. Spoken-command takes pass
  through untouched, and a patch logs the answer so `voxtype-log` keeps it as
  `cleaned` beside the raw text.
  [`pkgs/voxtype-clean/`](pkgs/voxtype-clean/),
  [`pkgs/voxtype-take-audio/post-process-result.patch`](pkgs/voxtype-take-audio/post-process-result.patch),
  [`dots/voxtype/.config/voxtype/config.toml`](dots/voxtype/.config/voxtype/config.toml)
- <a id="refined-dictation"></a>**Think aloud, get concise prose typed, with
  the words as spoken one paste away.** A second dictation bind marks its take,
  and loads the local 35B-A3B while you speak; the post-process command then
  rewrites the take in your voice, false starts and repeats gone, beside the
  usual word-fix cleanup. A guard keeps the plain cleanup when the rewrite
  isn't shorter, keeps under 30% of the take, opens with a preamble, quotes
  itself, or brings words the take never used (an answer, not a rewrite). The
  rewrite is typed and the plain cleanup copied, with a toast; a reject bind
  copies it again and marks the take rejected. Each refined take, with its
  verdict, guard reason and latencies, lands in a log no age rule reaches, for
  tuning. Automatic detection (Jev's Nouls, or a local yes/no) is built in but
  off: against Claude's labels on 197 long takes neither reached 85% agreement.
  [`pkgs/voxtype-clean/voxtype-clean.py`](pkgs/voxtype-clean/voxtype-clean.py),
  [`dots/niri/.config/niri/config.kdl`](dots/niri/.config/niri/config.kdl)
- <a id="dictation-agent-context"></a>**Dictating to a coding agent, the
  local model knows what it just said.** A take made while the focused niri
  window is a WezTerm whose herdr pane is a Claude pane, or the prompt pane
  beside one, finds that Claude's session (by its process's herdr pane and
  socket) and hands the local model the last prompt and the end of the last
  reply, 2,000 characters at most, as context only. The lookup talks to
  niri's and herdr's sockets directly and gives up after 0.3 s; it never
  reaches Jev. Off for now: replayed on 100 logged takes, the word-fix
  cleanup answered the agent 3 times (all guarded out), so it is meant for
  the refine rewrite alone, once that is replayed too.
  [`pkgs/voxtype-clean/voxtype-clean.py`](pkgs/voxtype-clean/voxtype-clean.py)
- <a id="voxtype-call-mute"></a>**Dictate during a call without the call
  hearing it.** Calls take a soundboard mic fed by a filter chain off the real
  mic, while voxtype and the Claude desktop app record the real mic directly. A
  user service follows `voxtype status --follow`, and `pw-dump --monitor` for
  Claude's capture stream, and mutes that filter chain's output stream from
  recording until voxtype is idle again or 0.5 s after Claude lets go of the
  mic, so soundboard sounds still reach the call. A toast says "Calls can't
  hear you" for as long as PipeWire reports that stream muted. Following state
  rather than voxtype's hooks covers every ending: typed, cancelled, no speech,
  errors, a model that fails to load, and the daemon stopping or crashing. It
  unmutes only a mute it made, gives up after 660 s if a recorder hangs, and the stream's mute isn't saved by WirePlumber,
  so a crash can't leave it muted past the session.
  [`pkgs/voxtype-call-mute/`](pkgs/voxtype-call-mute/),
  [`modules/roles/workstation/dictation.nix`](modules/roles/workstation/dictation.nix),
  [`dots/DankMaterialShell/.config/DankMaterialShell/plugins/micStatus/`](dots/DankMaterialShell/.config/DankMaterialShell/plugins/micStatus/)
- <a id="voxtype-command"></a>**Spoken commands on their own bind.**
  `Mod+Ctrl+'` records a voxtype take with `--file`, so its text is never
  typed; the second press runs `voxtype record stop --wait`, which blocks on
  voxtype's completion sidecar, and runs the shell command whose phrase
  matches what was heard ("meme save" runs `meme-add`). Matching ignores case,
  spaces and punctuation and allows one edit per four letters, a tie being no
  match, and a miss toasts `No command: <text>`. The phrase map is a
  hand-edited `commands.toml` in the dotfiles, read on every take. A take
  started from dictation's bind has no file, so the same press just stops it.
  [`pkgs/voxtype-command/`](pkgs/voxtype-command/),
  [`dots/voxtype/.config/voxtype/commands.toml`](dots/voxtype/.config/voxtype/commands.toml)
- <a id="voxtype-compare"></a>**Pick a dictation model by your own voice.**
  `voxtype-sample` records the default source as 16 kHz mono WAV into a private
  dir pruned after 30 days; `nix run ~/nixos#voxtype-compare` runs
  `voxtype transcribe` on each sample with Whisper small.en, medium.en and
  large-v3-turbo on Vulkan and Parakeet TDT 0.6b v3 on ONNX, printing each
  model's text, wall time and transcription time. `voxtype-sample -r` shows
  a committed list of sentences full of this setup's jargon one at a time and
  saves each reading with its text as a `.txt` beside it; for those samples
  the comparison also prints each model's word error rate (word-level
  Levenshtein on lowercased, punctuation-free text) and a per-model mean, so
  models are scored rather than judged by eye. Every model is pinned by
  URL and hash but lives only in the flake package, so the ~6 GB reaches the
  store when the comparison first runs, not with the system.
  [`pkgs/voxtype-compare/`](pkgs/voxtype-compare/),
  [`pkgs/voxtype-sample/`](pkgs/voxtype-sample/),
  [`pkgs/voxtype-models.nix`](pkgs/voxtype-models.nix)
- <a id="yt-transcript"></a>**YouTube transcripts that spell the names
  right.** YouTube's captions turn "Qwen" into "Quinn" and 1,048,576 into
  "1,48,576", which then misleads the model you ask about the video.
  `yt-transcript <id|url>` downloads the audio and runs Whisper large-v3-turbo
  on Vulkan (28 minutes of video in 45 s on an RX 9070 XT). `--prompt` takes
  the names to expect; passed as a bare list they barely help, so the script
  words them as `Glossary: …` and carries that into every 30 s window. It uses
  YouTube's captions when the GPU is busy, Whisper fails or the host has no
  model, and says so on stderr.
  [`pkgs/yt-transcript/`](pkgs/yt-transcript/)
- <a id="mic-scenarios"></a>**Repeatable raw mic recordings for noise
  suppression and STT A/B tests.** `mic-scenarios` walks through a
  hand-edited list of scenarios (room noise, quiet voice, typing while
  speaking, music from the speakers) and records each as 48 kHz float mono
  straight from the audio interface's ALSA node, upstream of any filter
  chain, refusing to fall back to another source when the node is missing.
  Read-aloud takes keep the text read beside them, a set keeps the preamp
  note and node it can't recover later, reruns record only what is missing,
  and `convert` makes 16 kHz copies `voxtype-compare` scores by word error rate.
  [`pkgs/mic-scenarios/`](pkgs/mic-scenarios/)
- <a id="say"></a>**A local `say` any script can call.** A user daemon keeps
  sherpa-onnx warm with two pinned voices, Piper for alerts (first audio
  ~0.2 s) and Kokoro for reading (~1 s, loaded on first use and unloaded when
  idle), and speaks sentence by sentence through `pw-cat`. Items queue, and
  `--now`, `--stop`, `--pause`, `--clear` and tags (`-t attn:1 -r` replaces a
  queued line) control them; `--list --json` shows the queue. Under DMS
  do-not-disturb or while a game is focused only `--urgent` speaks, and a cut
  item resumes at its sentence.
  [`pkgs/say/`](pkgs/say/),
  [`modules/roles/workstation/say.nix`](modules/roles/workstation/say.nix)
- <a id="dictation"></a>**Local dictation from a niri bind.** voxtype runs
  Whisper `small.en` on Vulkan as a user daemon (about 0.2 s for a 15 s clip on
  an RX 9070 XT, 0.6 s on an Arc 140V), with the model fetched by the flake
  rather than at runtime. `Mod+'` toggles recording and `Mod+Shift+'` discards
  it. The text is typed through a long-lived `dotoold`, so no dictation waits
  ~0.7 s for a fresh uinput keyboard, and kanata is told to leave that keyboard
  alone, so dictated text never passes through home-row tap-hold.
  [`modules/roles/workstation/dictation.nix`](modules/roles/workstation/dictation.nix)
- <a id="alarm"></a>**Timers and alarms that follow you between machines.**
  `alarm 10m tea` or `alarm 7:30 standup` (also from a fuzzel prompt on Mod+A)
  writes one small file per alarm into a Syncthing folder; on each host a path
  unit mirrors those files as transient systemd calendar timers, which still
  ring after a suspend. Ringing loops a sound under a critical notification
  with Dismiss and Snooze. Dismissing on one machine deletes the file, which
  silences the other, and alarms missed while a machine was off are reported
  rather than rung. `alarm weekdays 7:30 gym` (or `daily`, `mon,wed,fri`) sets a
  repeating one: a calendar timer that stays after ringing, whose snooze delays
  only the ring going off now and whose `alarm skip` silences just the next
  ring. `alarm ls --json` feeds a DMS bar countdown in
  the dotfiles.
  [`pkgs/alarm/`](pkgs/alarm/) ·
  [`alarm.nix`](homes/modules/alarm.nix)
- <a id="gcal-alarms"></a>**Alarms 10 minutes before every calendar event.** An
  hourly user timer reads Google Calendar's secret iCal address (a sops secret,
  so no OAuth app), expands today's occurrences with `recurring-ical-events`
  (repeats, exceptions and moved instances; all-day events skipped) and keeps
  one `alarm` before each: added, relabelled or removed as the calendar
  changes, while hand-set alarms are never touched. Each alarm's ID hashes the
  event and its start, so both machines can run it and write the same bytes
  into the synced folder, and an unreachable feed changes nothing. Cancelling
  one keeps its file, marked, until its time has passed, so the next run on
  either machine doesn't add it back.
  [`pkgs/gcal-alarms/`](pkgs/gcal-alarms/) ·
  [`alarm.nix`](homes/modules/alarm.nix)
- <a id="backlog"></a>**Ideas straight into a project's GitHub backlog.**
  Mod+B picks the project (guessed from the focused window, then the most
  recently used) and opens a small floating nvim: the first line is the
  title, the rest a Markdown body of any length. `:wq` files it with `gh` in
  the background as a `needs-triage` + `capture` issue, so the window is gone
  at once. `backlog add [project] "…"` does the same from a shell or an agent,
  guessing from the working directory. An image pasted into the buffer (or
  `--image FILE`) is kept beside the text by path, then committed to one
  private attachments repo on filing and embedded where it was pasted;
  `backlog upload FILE` uploads one alone and prints its URL, for a comment.
  `:q!` keeps the text as that project's draft, back in the editor next time
  and marked in the picker; emptying the buffer discards it. Offline, the
  idea and its images
  are queued and filed by the next capture or a 15-minute timer; a public repo
  is refused unless its entry says `public_ok`. Projects come from a YAML file
  in the dotfiles, so adding one needs no rebuild. Reading back, `backlog
  fetch N DIR` downloads an issue's embedded images with `gh`'s auth, and
  `backlog triage-list` prints each open issue on one line, for picking work
  without reading every body.
  [`pkgs/backlog/`](pkgs/backlog/) ·
  [`backlog.nix`](homes/modules/backlog.nix) ·
  [`config/backlog.lua`](dots/nvim/.config/nvim/lua/config/backlog.lua)
- <a id="area-label"></a>**Area labels for new issues, from Jev.** An hourly
  timer asks TypeSafe's Jev one yes/no question per area label about each
  open issue that has none, and adds those above 0.7. Each issue is asked
  about once, so one that no area fits isn't resent; a title about privacy or
  security never leaves the machine and waits for triage. Against 30
  hand-labelled issues, Jev beat a local Qwen3.5-4B on precision (0.95 vs
  0.6). [`pkgs/area-label/`](pkgs/area-label/)
- <a id="removable-drives"></a>**Removable drives mounted as you.** udisks2
  and a udiskie user service, so FAT and exFAT files aren't owned by root.
  [`modules/roles/workstation/storage.nix`](modules/roles/workstation/storage.nix),
  [`homes/modules/udiskie.nix`](homes/modules/udiskie.nix) ·
  [ea64d1a](https://github.com/HefKer/nixos-config/commit/ea64d1a)

- <a id="unit-grants"></a>**Passwordless `systemctl` for chosen verbs on
  chosen units.** `custom.unitGrants.<name> = { units; verbs; }` writes a
  polkit rule letting the user run only those verbs on those system units, and
  not from an SSH session's own shell (polkit counts every user unit as local,
  so one started over SSH still passes); anything else still asks for a
  password. A VM test proves it. [`modules/core/unit-grants.nix`](modules/core/unit-grants.nix),
  [`checks/unit-grants.nix`](checks/unit-grants.nix)

- <a id="steam-update"></a>**Steam opens without its update wait.** A
  user timer starts Steam windowless 10 minutes into each session and every 12
  hours, waits until the client has started (its updater runs first) and,
  unless `custom.home.steamUpdate.waitForGames` is off, until no game update
  has been running for a minute (at most 4 hours, read from
  `content_log.txt`), then runs `steam -shutdown`. It skips if Steam is already running and leaves it
  running if a Steam or game window opened meanwhile, so updates land without
  Steam staying resident. [`pkgs/steam-update/`](pkgs/steam-update/),
  [`homes/modules/steam-update.nix`](homes/modules/steam-update.nix)

- <a id="steam-config"></a>**Steam per-game settings as Nix.** The gaming role
  imports [steam-config-nix](https://github.com/different-name/steam-config-nix),
  so each game's env, wrappers, extra arguments, DLL overrides, update
  behaviour and Proton build live in a table keyed by app ID instead of Steam's
  own files; its patcher writes them once Steam has closed. GE-Proton is pinned
  ahead of nixpkgs by an overlay that throws once nixpkgs catches up, so the pin
  can't go stale.
  [`modules/roles/workstation/gaming/steam-config.nix`](modules/roles/workstation/gaming/steam-config.nix),
  [`modules/roles/workstation/gaming/packages.nix`](modules/roles/workstation/gaming/packages.nix)

- <a id="mod-archive"></a>**A content-addressed game-mod archive.** `mod fetch`
  takes a GitHub release asset, Thunderstore package, Nexus file (API key, plus
  an `nxm://` link without Premium), Steam Workshop item (anonymous steamcmd,
  else the running Steam client subscribes and downloads it, no login stored),
  plain URL or hand download, files it once by sha256 with a record of its
  source, ids and version, adds it to the Nix store under a GC root, and prints
  a Nix entry. The entry builds to the same store path whether Nix fetches the
  pinned URL or takes the archived copy, so a mod whose page dies still builds;
  a hand-downloaded Nexus file is identified by its md5 through Nexus's keyless
  API. `mod search`, `mod info` and `mod outdated` find a mod on Nexus and the
  Workshop, print one from any of the four sources, and say which entries of a
  mod list have a newer file, all without a key; `mod labels` lists each
  selection's mods with whether they were tested on this build. [`pkgs/mod/`](pkgs/mod/),
  [`modules/roles/workstation/gaming/mods/archive.nix`](modules/roles/workstation/gaming/mods/archive.nix)

- <a id="mod-deploy"></a>**Game mods declared per game, picked per launch
  over an untouched install.** A game's mod list is Nix: each `mod fetch` entry
  tagged with side and type and the mods it requires. Each named selection (solo,
  online) picks sides, types and at most one playthrough; requirements come
  along, a missing one fails eval, and a hold on a broken build drops it and its
  dependents until an update moves its hash. A mod a world can't lose is marked
  permanent, so a hold that would drop it fails eval, and its selection can be
  paused alone instead; a test mark records what was seen working, until the file
  or the game build changes. Each selection's archives unpack
  into one store directory, failing on a file outside the game's roots or an
  undeclared clash. Steam's launch wrapper runs the game in a bwrap overlay of
  that tree and a writable dir of the selection's own over the install dir, with
  its own saves bind-mounted in; a launcher per selection picks it, and one more
  opens the game's cheat sheet of mod keys, a Markdown file you write, which a
  niri window rule on `mods-keys` floats over the game. A game build the list
  wasn't verified on launches vanilla with a notification, and a path unit on
  Steam's manifest says so once per build when the update lands, before you sit
  down to play.
  [`modules/roles/workstation/gaming/mods/`](modules/roles/workstation/gaming/mods/)

- <a id="mod-load-test"></a>**A command that tells whether a modded game still
  loads, without showing it.** `mods-test palworld solo` starts the game through
  Steam in a headless `cage`, muted, over throwaway copies of its saves, settings
  and Proton prefix, waits for the main menu in the mod loader's log, takes a
  screenshot, stops it, and lists the errors the last real launch didn't have. It
  refuses while a game runs, gives way when you start one, and proves the real
  files unchanged; `--from` tries a mod list from any checkout before a rebuild.
  [`modules/roles/workstation/gaming/mods/load-test.sh`](modules/roles/workstation/gaming/mods/load-test.sh),
  [`modules/roles/workstation/gaming/mods/launch.sh`](modules/roles/workstation/gaming/mods/launch.sh)

- <a id="nix-fish-completions"></a>**Fish completions generated from Nix
  data.** A package writes `share/fish/vendor_completions.d/<cmd>.fish` from the
  same attrset its script is built from, so a new entry completes with no second
  edit and no dotfile: `mods-pick` offers the games, then that game's selections.
  [`modules/roles/workstation/gaming/mods/default.nix`](modules/roles/workstation/gaming/mods/default.nix),
  [`pkgs/mod/default.nix`](pkgs/mod/default.nix)

- <a id="pal-recipe-hider"></a>**A Palworld mod that hides recipes you're done
  with.** At a crafting bench, an item you keep forever (bags, Pal gear, lanterns,
  feed bags) leaves the list once you have crafted it, judged by the game's own item
  kind and craft record. Of a weapon or armor in several rarities only the highest
  shows, and crafting a tool, glider or shield hides the ones it outgrew. Shift+click
  hides or brings back a recipe, which always beats the automatic rules; Shift+F10
  shows the hidden ones tinted. Choices are kept per world outside the save, and
  anything the game stops answering leaves every recipe showing.
  [`pkgs/pal-mods/mods/RecipeHider/`](pkgs/pal-mods/mods/RecipeHider/)

- <a id="pal-cage-walk-in"></a>**A Palworld mod that lets you walk into viewing cages.**
  Trade with a merchant you caught without waiting for them to wander to the edge. The
  walls stop blocking only the player's own collision channel, so Pals stay in, and
  nothing is written to the save. Single-player.
  [`pkgs/pal-mods/mods/CageWalkIn/`](pkgs/pal-mods/mods/CageWalkIn/)

- <a id="pal-mod-template"></a>**A tested starting point for Palworld Lua mods.**
  `new-mod MyMod` copies a working UE4SS mod and prints its mod-list entry. Shared
  code, copied in at build time, covers what each mod would otherwise get wrong:
  key binds that queue nothing while idle, blueprint hooks that wait for their
  class, settings and per-world state that survive a damaged file, and a part a game
  update broke turning itself off and saying so in the game's own banner. The build runs every mod's real `main.lua` against a stand-in for UE4SS, so
  its keys, restarts and failures are tested without the game.
  [`pkgs/pal-mods/`](pkgs/pal-mods/)

- <a id="sun-haven-shorter-animations"></a>**A Sun Haven mod that shortens tool swings and skips
  the mine cart.** Pickaxe, axe, hoe, watering can and scythe swing twice as fast, on top of
  your own bonuses, with the speed set from F1; weapons and the fishing rod keep theirs.
  Picking a mine floor goes straight there: the mod enters the portal the cart was rolling
  towards, so the game's own checks still run, and any failure leaves the normal ride. Items on
  the ground reach you and your bag three times as fast. The
  build compiles it without the game's files and runs it under the real BepInEx against
  stand-in game classes.
  [`pkgs/sun-haven-mods/`](pkgs/sun-haven-mods/)

- <a id="sun-haven-hand-in-anywhere"></a>**A Sun Haven mod that hands in quests from the quest
  log.** A finished bulletin board or side quest gets a Hand in button there, so you don't have to
  find the NPC. It runs what talking to them would: the reward window, friendship and follow-up
  quests. Quests that end in a cutscene or at a place, and the main story, get no button.
  A notice board quest you already have the items for, in the bag or in chests, is handed in as you accept it.
  [`pkgs/sun-haven-mods/mods/HandInAnywhere/`](pkgs/sun-haven-mods/mods/HandInAnywhere/)

- <a id="sun-haven-reward-picker"></a>**A Sun Haven mod that picks your quest rewards.** Where a quest lets
  you choose, it takes what a quest, the museum, better gear or a new dish needs, else a lasting bonus, else experience for
  your lowest skill, else money, and says what it picked over what. Gear, pets and cosmetics still open the window:
  [`pkgs/sun-haven-mods/mods/RewardPicker/`](pkgs/sun-haven-mods/mods/RewardPicker/)

- <a id="sun-haven-quest-guide"></a>**A Sun Haven mod that leads you to a quest's NPC, shop or
  place.** A "Guide me" button in the quest log puts an arrow on screen, through doors and areas:
  first to what the quest wants, whichever of it is the shortest walk away, then to the NPC, wherever they are right now. For things no shop
  sells it says how to get them: crop and season, fishing spot, mine floors, recipe, monster. On a hunt it counts the monsters nearby and moves on once an area has none left. The mine
  cart says which floor open to you has most of the ores you still need. Its list is generated from the installed game's own files:
  [`pkgs/sun-haven-mods/mods/QuestGuide/`](pkgs/sun-haven-mods/mods/QuestGuide/)

- <a id="sun-haven-mine-keys-anywhere"></a>**A Sun Haven mod that uses mine keys from the bag.**
  Right-click a key on a mine floor: it opens that floor's gate by the game's own rules and takes
  you to the next floor, without the walk back to gate and cart. A key that doesn't fit isn't spent.
  A floor also goes on dropping rusty keys after its first, each as rare as that one, and they stay in
  your bag where the game takes them away in every new area. Keys in your chests, on any farm, open mine
  gates, the world's locked chests and the mines of Nel'Vari as if you carried them:
  [`pkgs/sun-haven-mods/mods/MineKeysAnywhere/`](pkgs/sun-haven-mods/mods/MineKeysAnywhere/)

- <a id="sun-haven-item-marks"></a>**A Sun Haven mod that marks the items worth keeping.** Small
  pictures sit on an item's icon in the bag, hotbar and chests: a temple while the museum still needs
  it, an exclamation mark while a quest wants it, a heart on food whose next bites still give
  a good lasting bonus, a present when [someone you know](#sun-haven-gift-notes) likes it. The tooltip names each
  quest and how many it wants, and each person, and how many your chests hold on each farm; an arrow
  stands over the chests near you that have it. A mine key's says how many gates and locked chests it can still open for good. A seed's says whether it still ripens this season, what a
  plant earns a day and what its crop is needed for. A shop's list says how many you still need of each thing, and which seed earns the most before the season ends. All of it is read from the game while it runs:
  [`pkgs/sun-haven-mods/mods/ItemMarks/`](pkgs/sun-haven-mods/mods/ItemMarks/)

- <a id="sun-haven-chest-terminal"></a>**A Sun Haven mod that turns a chest named Terminal into the
  window to all of them.** It lists and searches what every chest on every farm holds, and a click takes
  a stack straight into the bag. Stash sends the bag to the chests that already hold each item, then to
  those named `Storage: Ores`, `Storage: Food, !Forage` or plain `Storage`, and what is over to the shipping portal, unless it
  sells for more crafted: a button crafts that at your stations, dishes you never ate first, then more of those that still make you stronger. Boxes you found open right from the list. It packs the
  food that restores most for its price, and gives the museum what it needs except each display's last item. How much to keep adds up what every unfinished quest, the museum, the
  people who like it and the hungriest recipe may still ask for, without saying which, plus everything the
  better tools and gear, stations, farm buildings and mine keys you can craft and lack would take, down to the ore. Each item's
  tooltip adds that up, and a list shows what was sold today. One button brings food that still makes you stronger to your bag, another the last items the museum's displays lack. While you have less gold than a goal you set, Stash
  sells what is over from the chests too, just enough to reach it. It can be set by
  hand; [Item Marks](#sun-haven-item-marks) shows it. Every write is read back and compared, and its test
  presses buttons at random while things break, counting that no item is lost or doubled. Each morning it says what came in the day before, what earned
  most and how far your gold, orb and ticket goals are:
  [`pkgs/sun-haven-mods/mods/ChestTerminal/`](pkgs/sun-haven-mods/mods/ChestTerminal/)

- <a id="sun-haven-crafts-to-chest"></a>**A Sun Haven mod that puts finished crafts away.** What a
  crafting table finishes goes into a chest nearby that already holds that item. It runs the game's own
  collecting, so gold per craft and the skills' bonus copies still count. Bee boxes, fishing nets and
  other machines are emptied too, also into chests named `Storage`:
  [`pkgs/sun-haven-mods/mods/CraftsToChest/`](pkgs/sun-haven-mods/mods/CraftsToChest/)

- <a id="sun-haven-scarecrow-range"></a>**A Sun Haven mod that shows what your scarecrows cover.**
  Each placed scarecrow gets a thin outline around its ground, filled in while you hold a
  scarecrow, seeds or a hoe; the game shows it only for the one in your hand:
  [`pkgs/sun-haven-mods/mods/ScarecrowRange/`](pkgs/sun-haven-mods/mods/ScarecrowRange/)

- <a id="sun-haven-crop-marks"></a>**A Sun Haven mod that shows what the tool in your hand is for.**
  With the watering can, crops not watered yet stand on blue; with a scythe, ripe ones stand on gold,
  with an axe, grown trees, and with a pickaxe, rocks that hold anything but
  plain stone, with a count above the toolbar of what is left of each. With a fishing rod, every fish in the water shows, those still needed in gold. The outline shows through trees
  and houses standing in front:
  [`pkgs/sun-haven-mods/mods/CropMarks/`](pkgs/sun-haven-mods/mods/CropMarks/)

- <a id="sun-haven-animal-care"></a>**A Sun Haven mod that cares for all your animals at once.** Pet or
  feed one and every other one around you gets the same, through the game's own code, so experience and
  friendship count. Feed comes from the chests of every farm, and what they give lands at your feet:
  [`pkgs/sun-haven-mods/mods/AnimalCare/`](pkgs/sun-haven-mods/mods/AnimalCare/)

- <a id="sun-haven-farm-rounds"></a>**A Sun Haven mod that says what your farms need today.** A card
  among your tracked quests counts ripe and dry crops, trees full of fruit, full machines and hungry animals on every
  farm, read from the save one area a frame; a click [leads you there](#sun-haven-quest-guide), or from
  one chore to the next until the farm is done. Near water it lists the fish you still need that bite there today. In a
  season's last week it lists the fish and crops you still need, only ones you have had before. Going to
  bed first shows what you would miss. A foraging round leads past everything to pick up, shake down or open
  in the areas you can walk to, nearest first, or past one thing only, such as wood, and a fishing trip to the water with the most fish you still need:
  [`pkgs/sun-haven-mods/mods/FarmRounds/`](pkgs/sun-haven-mods/mods/FarmRounds/)

- <a id="sun-haven-replant"></a>**A Sun Haven mod that plants again when you harvest.** Cutting a crop
  that gives only once puts in what your quests, a Snaccoon you met, the museum or a dish you haven't eaten still lack, else what earns
  the most a day, sold as it is or crafted at your stations as far as they keep up, else the same again. Flowers stay
  flowers. Seeds come from your bag or the chests of any farm, and the ground is as wet as before. Seeds you don't have are bought at the shop's price. It leaves the plot empty when
  nothing would ripen this season or your money is out, and says what it planted and why once you are done harvesting.
  One click on the [to-do page](#sun-haven-what-to-do) fills the tilled beds that stand empty, after showing with what and for how much:
  [`pkgs/sun-haven-mods/mods/Replant/`](pkgs/sun-haven-mods/mods/Replant/)

- <a id="sun-haven-walk-by-foraging"></a>**A Sun Haven mod that picks up forage as you walk by.** No
  key and no stop, with your foraging bonuses. Trees, chests and what has to be broken stay as they are:
  [`pkgs/sun-haven-mods/mods/WalkByForaging/`](pkgs/sun-haven-mods/mods/WalkByForaging/)

- <a id="sun-haven-walk-by-watering"></a>**A Sun Haven mod that waters as you walk by.** Dry and burning crops
  right beside you get their water from the can in your bag, until it is empty, with the usual experience:
  [`pkgs/sun-haven-mods/mods/WalkByWatering/`](pkgs/sun-haven-mods/mods/WalkByWatering/)

- <a id="sun-haven-auto-eat"></a>**A Sun Haven mod that eats when you run low.** Below 40% health or 20% mana,
  both up to you, it eats something from the bag in an instant: first what still gives a lasting bonus, then what costs
  least for what it restores, and when it gets dangerous whatever helps most. Potions are kept for that, and what a
  quest or the museum wants, as [Item Marks](#sun-haven-item-marks) knows it, is never eaten:
  [`pkgs/sun-haven-mods/mods/AutoEat/`](pkgs/sun-haven-mods/mods/AutoEat/)

- <a id="sun-haven-warp-home"></a>**A Sun Haven mod that warps home and back.** H takes you to your farm, and
  H again to the spot you left, for the rest of the day. Not out of a fight, a cutscene or a festival, and never back into an arena, a
  boss or a mine that costs a key:
  [`pkgs/sun-haven-mods/mods/WarpHome/`](pkgs/sun-haven-mods/mods/WarpHome/)

- <a id="sun-haven-easy-fishing"></a>**A Sun Haven mod that fishes for you.** Cast once: a fish comes to the
  bobber wherever it was, bites soon and is pulled in without the minigame, and the line goes out again until you
  move, click or fill the bag. Fish you still need, as [Farm Rounds](#sun-haven-farm-rounds) knows them, come first, if that water
  has them this season. Each of the four can be switched off:
  [`pkgs/sun-haven-mods/mods/EasyFishing/`](pkgs/sun-haven-mods/mods/EasyFishing/)

- <a id="sun-haven-dash-flight"></a>**A Sun Haven mod that lets you keep dashing in mid-air.** Once the
  game's own dashes are used up, each jump is another full dash at the same height, for a little mana.
  Hold the key to fly over pits and across the map, let go to land. Dashing passes the borders around
  parkour pits anywhere, not only at the jump spots, while walls still hold:
  [`pkgs/sun-haven-mods/mods/DashFlight/`](pkgs/sun-haven-mods/mods/DashFlight/)

- <a id="sun-haven-skill-plan"></a>**A Sun Haven mod that reserves skill points ahead of time.** Click
  skills you can't pay for yet, rank by rank, and each level up goes to the next in line by itself. One
  whose tier is still closed waits while the points behind it open the tier:
  [`pkgs/sun-haven-mods/mods/SkillPlan/`](pkgs/sun-haven-mods/mods/SkillPlan/)

- <a id="sun-haven-smart-crushing-blow"></a>**A Sun Haven mod that aims the Crushing Blow skill.** Its
  splash damage hits a few rocks anywhere on the floor instead of those close by: ores first, then
  pots and crates, then the stones farthest from you, cracked ones before whole ones. Chance and damage stay the game's:
  [`pkgs/sun-haven-mods/mods/SmartCrushingBlow/`](pkgs/sun-haven-mods/mods/SmartCrushingBlow/)

- <a id="sun-haven-straight-to-bag"></a>**A Sun Haven mod that puts what you mine and chop straight in
  the bag.** Rocks, trees, logs and fruit, from any distance. What doesn't fit lies on the ground as
  before: [`pkgs/sun-haven-mods/mods/StraightToBag/`](pkgs/sun-haven-mods/mods/StraightToBag/)

- <a id="sun-haven-gift-notes"></a>**A Sun Haven mod that remembers what everyone likes, without
  spoilers.** Hover a portrait in the relationships tab for the gifts you gave and how they were
  taken, plus what their journal and the things in their home gave away, what in your bag they haven't
  tried yet, and what you own that they like. Whoever can still get a gift today has a button that
  [leads you to them](#sun-haven-quest-guide), and one round leads past all of them, nearest first, with a gift picked for each. A birthday shows as a card
  among your tracked quests until you gave a gift. Beside a person, a second key gives them something they
  like out of any chest, or something you have to spare that they never got, and they wait for you meanwhile. Notes sit beside the saves, never in them:
  [`pkgs/sun-haven-mods/mods/GiftNotes/`](pkgs/sun-haven-mods/mods/GiftNotes/)

- <a id="sun-haven-track-anything"></a>**A Sun Haven mod that puts repairs, sleeping Snaccoons and
  recipes in your quest log.** A broken building's sign and a Snaccoon get an "Add to my quests"
  answer, a Snaccoon also "Feed it what you have" from every chest, and a recipe you can't make yet a "Track" button. Each then counts its materials and gold
  like a quest, and goes away once done. The entries stay out of the save, so it loads without the mod:
  [`pkgs/sun-haven-mods/mods/TrackAnything/`](pkgs/sun-haven-mods/mods/TrackAnything/)

- <a id="sun-haven-what-to-do"></a>**A Sun Haven mod for "what should I do now?"** A page from the bag
  lists what waits: quests to hand in or accept, monsters to hunt, mail, farm chores, forage, fish, useful crafts for idle stations, trees to fell, gifts, repairs, better
  gear, mine keys, the next step for your house, barns, animals, mount and totems, food that makes you stronger for good, things for the museum, and what is there only on some days, like the arena or a festival. The evening before a festival it says when it starts, what its stalls take and how much to bring for the food there still worth eating, and once it starts the arrow leads there. Add any of them to your quests, and each leaves the log by itself once it
  is done. A new quest you don't want can be ignored, and restored from the end of the page, and one you lack items for says how to get them. Only people, places, boards and broken buildings you have come across are listed. Most lines come from
  the mods around it, such as [this one](#sun-haven-track-anything), and stay away without them:
  [`pkgs/sun-haven-mods/mods/WhatToDo/`](pkgs/sun-haven-mods/mods/WhatToDo/)

- <a id="sun-haven-craft-from-any-farm"></a>**A Sun Haven mod that crafts and repairs from the
  chests of every farm.** A crafting table, a broken building's sign and a shop that wants items, and the griffon that wants a berry, count and take what lies in your other houses, barns and farms too, currencies included, with a
  switch per farm in the crafting and chest windows. Those chests exist only in the save, so each one is
  written, read back and compared before it replaces the old. Online, only chests nearby count:
  [`pkgs/sun-haven-mods/mods/CraftFromAnyFarm/`](pkgs/sun-haven-mods/mods/CraftFromAnyFarm/)

- <a id="sun-haven-quest-overview"></a>**A Sun Haven mod that says what your quests still need, at a
  glance.** Each name in the quest list gets a small second line with what is missing, and turns green
  with where to go once you have it all. A crop still wanted says how many days it takes, or when those
  you planted are ripe, in red when that is past the quest's last day. Ready quests come first, then those about to run out, and
  one that only waits for crops or crafts under way leaves the side of the screen until they are done:
  [`pkgs/sun-haven-mods/mods/QuestOverview/`](pkgs/sun-haven-mods/mods/QuestOverview/)

- <a id="sun-haven-queue-times"></a>**A Sun Haven mod that says how long the crafting queue takes.**
  The total stands beside the progress bar; hover an item for its own time and when it is ready:
  [`pkgs/sun-haven-mods/mods/QueueTimes/`](pkgs/sun-haven-mods/mods/QueueTimes/)

- <a id="sun-haven-recipe-hider"></a>**A Sun Haven mod that shortens crafting lists.** Stations and
  furniture you have, and tools, weapons and armor you have or are making as good or better, stay out of the list unless a
  quest asks for one; a small button hides or brings back any other. Search still finds them all, one switch shows them,
  and what you track or can make now comes first:
  [`pkgs/sun-haven-mods/mods/RecipeHider/`](pkgs/sun-haven-mods/mods/RecipeHider/)

- <a id="sun-haven-crafting-book"></a>**A Sun Haven mod with every recipe in one window.** From the bag
  or any station: search, filter by kind, sort, and group by kind or station. A row shows what you have
  of what it takes and crafts it on the spot, at a station around you or on another farm of yours. Lacking
  parts? One click, also from a quest that asks for something you can make or a tracked recipe, lists what to make first, in order and with a button each, and what is left to gather. The
  same window lists what every station is making, with the time left, and takes out what is done, and suggests what the idle ones could
  make of what your chests can spare, days of it at once and all with one click. A
  station you only used somewhere else it [leads you to](#sun-haven-quest-guide). It lists only stations you have, have used or could make,
  so nothing later in the game is given away. A station's own search that finds nothing says who makes it:
  [`pkgs/sun-haven-mods/mods/CraftingBook/`](pkgs/sun-haven-mods/mods/CraftingBook/)

- <a id="sun-haven-split-crafts"></a>**A Sun Haven mod that shares a big craft between your stations.**
  Craft twenty bars at one furnace and every furnace around you gets its part, each bar going where it
  is done first, so a busy one gets fewer:
  [`pkgs/sun-haven-mods/mods/SplitCrafts/`](pkgs/sun-haven-mods/mods/SplitCrafts/)

- <a id="own-mods-skill"></a>**Rules an agent follows when it writes your mods.** A
  bundled `own-mods` skill covers any program that loads others' code, with a short
  file each for Palworld, Sun Haven, Vesktop and Minecraft. A bind is the last resort after acting
  alone, acting in context, or a menu behind one leader key; an option has to be a
  trigger, a taste, a list of game content or an off switch; an update that breaks a
  part turns off that part and says so. Publishing is a separate step with its own
  checklist.
  [`pkgs/own-mods/`](pkgs/own-mods/)

- <a id="game-mods-skill"></a>**An agent skill that mods a game and remembers
  what it learned.** It pins the installed build from the Steam manifest and the
  patch notes, researches each mod against that patch (Nexus through its keyless
  GraphQL API, since its pages refuse scripts), checks it against the installed
  ones for shared keys, hooked functions and what a world loses if it goes, then
  fetches, tags and builds it. A broad search ends in a private picture page with
  a starter set already on and Yes / Later / No per mod; an annoyance tries the
  game's own settings and the installed mods before a new one. Preferences, every
  mod judged and a cheat sheet of keys carry over between sessions.
  [`.claude/skills/game-mods/`](.claude/skills/game-mods/)

- <a id="qutebrowser-caret"></a>**Caret mode on Trusted Types pages.**
  qutebrowser's `caret.js` fills a `<style>` through `innerHTML`, which YouTube,
  Google and GitHub reject, so caret mode never starts there; a `postPatch`
  swaps it for `textContent`, with `--replace-fail` so the build breaks once
  upstream changes the line.
  [`modules/roles/workstation/packages.nix`](modules/roles/workstation/packages.nix)

- <a id="mpv-anilist-updater"></a>**mpv sets AniList progress, token from
  sops.** mpv-anilist-updater keeps its token, cache and queue beside the
  script, which is read-only in the store, so the package patches the token to
  a sops secret's path and the cache and queue to
  `~/.local/state/mpv/anilist-updater/`, and pins its Python.
  [`pkgs/mpv-anilist-updater/`](pkgs/mpv-anilist-updater/),
  [`modules/roles/workstation/packages.nix`](modules/roles/workstation/packages.nix)

### Sync

- <a id="syncthing"></a>**Syncthing with no first-scan gap.** One table of
  peers and folder rows builds every host's devices and folders, and each
  folder's whole `.stignore` is composed from shared lists and written by
  activation before the service starts, since `ignorePatterns` only lands
  after the first scan. App-state folders sync only named paths, and the
  host's identity comes from sops. Discovery, relays and NAT are off, so peers
  meet only at their Tailscale addresses.
  [`homes/modules/syncthing/`](homes/modules/syncthing/)
- <a id="sync-resolve"></a>**Settle sync conflicts without the busywork.**
  `sync-resolve` deletes conflict copies that are identical, stale app state
  or a git index, or Claude transcripts whose every message the live one
  has, keeps a diverged git ref as a `sync-conflict/<host>/<ref>` branch, and 3-way merges a git-tracked file against the last commit before
  the conflict (not HEAD, which would revert everything since). The rest it
  asks about one by one, naming the peer each copy came from; `--dry-run`
  shows the plan.
  [`pkgs/sync-resolve/`](pkgs/sync-resolve/)

### Networking

- <a id="headless-role"></a>**A headless host in one line.**
  `custom.roles.headless.enable` opens SSH on the LAN to one key per admin
  device, listed once in `consts.adminKeys`, with passwords and root login
  off. The user's password comes from a sops hash decrypted before users are
  created, so sudo asks for it and a keyboard and monitor still work as a
  rescue, and `users.mutableUsers = false` keeps that hash the only password.
  `nixos-rebuild --target-host` needs no trusted Nix user: the desktop signs
  what it builds and the host trusts that one key.
  [`modules/roles/headless/default.nix`](modules/roles/headless/default.nix),
  [`hosts/desktop/deploy.nix`](hosts/desktop/deploy.nix),
  [`modules/core/networking.nix`](modules/core/networking.nix)
- <a id="pi-sd-image"></a>**A Raspberry Pi that boots its own config.** The Pi
  is an ordinary host, and nixpkgs' `sd-card` image variant turns it into a
  card that is that host from first boot, with no extra flake input:
  `nix build .#nixosConfigurations.pi.config.system.build.images.sd-card`. An
  x86 machine builds it through one `boot.binfmt.emulatedSystems` line, and on
  the mainline kernel almost everything comes from the binary cache.
  [`modules/platforms/pi/boot.nix`](modules/platforms/pi/boot.nix),
  [`hosts/desktop/deploy.nix`](hosts/desktop/deploy.nix)
- <a id="vpn-torrent"></a>**Torrents that can only leave through the VPN.**
  qbittorrent-nox runs in a VPN-Confinement network namespace whose only route
  out is a Proton WireGuard tunnel from sops, started on demand without sudo
  through a polkit rule and torn down when it stops. A sidecar renews Proton's
  NAT-PMP port every 45s, opens it in the namespace firewall and sets it as
  qBittorrent's listening port, so seeding works. A qBittorrent launcher entry
  starts it, waits for the WebUI and opens it, with a Stop action.
  [`modules/roles/workstation/vpn.nix`](modules/roles/workstation/vpn.nix)
- <a id="torrent-scan"></a>**Scan each finished torrent.** qBittorrent's
  run-on-finish only drops the path in a queue folder, so its sandbox stays
  shut; a user path unit then runs ClamAV and looks up each executable and
  archive's hash on VirusTotal through the VPN proxy, and notifies the verdict.
  [`modules/roles/workstation/torrent-scan.nix`](modules/roles/workstation/torrent-scan.nix),
  [`pkgs/torrent-scan/default.nix`](pkgs/torrent-scan/default.nix)
- <a id="vpn-browsing"></a>**Browsing through the VPN, with per-site
  exceptions.** The same namespace serves a SOCKS5 proxy, and a Privoxy user
  service in front of it sends everything there except a list of direct
  sites, kept gitignored in the dotfiles root and rewritten into Privoxy's
  config by a path unit, which Privoxy reloads without a restart. Works for
  QtWebEngine, which ignores PAC files.
  [`homes/modules/privoxy.nix`](homes/modules/privoxy.nix)
- <a id="proxy-watch"></a>**Notice sites blocked on the VPN exit.** Privoxy
  logs connections at `debug 2`, and a user service follows its journal for
  failed SOCKS hops. Each failing host is retested through Proton and directly,
  at most once an hour; one that fails only through Proton gets a notification
  whose "Go direct" button appends it to the direct list.
  [`homes/modules/privoxy.nix`](homes/modules/privoxy.nix)
- <a id="class-mode"></a>**Quiet laptop on campus Wi-Fi.** A user service
  follows `nmcli monitor`; while the campus profile is active, DMS
  do-not-disturb is on and the default sink is muted, with a toast each way.
  The prior DND (timed included) and mute state is recorded in
  `$XDG_STATE_HOME`, so leaving restores it even after a reboot, and only what
  class mode set is undone: a change made on campus stays. Checking the active
  connections at start covers logging in already connected.
  [`pkgs/class-mode/`](pkgs/class-mode/),
  [`hosts/lenovo/class-mode.nix`](hosts/lenovo/class-mode.nix)
- <a id="idle-lock"></a>**Idle lock on one host of a shared shell config.**
  DMS keeps its lock timeout in a `settings.json` both hosts share, so the
  laptop's idle lock is a host-only swayidle user service instead, locking
  through `loginctl lock-session` (DMS's own lock path). It skips the lock
  while the lid-awake bar toggle's unit is active, since swayidle ignores
  logind inhibitors.
  [`hosts/lenovo/idle-lock.nix`](hosts/lenovo/idle-lock.nix)
- <a id="charge-cap"></a>**IdeaPad/Yoga charge cap that a manual override
  survives.** A udev rule sets the battery's `charge_types` to `Long_Life`
  (`ideapad_acpi`'s conservation mode) once per boot, when the driver attaches
  it, and flags the battery in the udev database so later change events (plug,
  unplug, resume) don't undo `echo Standard > …/charge_types` for a long day.
  No TLP, so it sits beside `power-profiles-daemon`.
  [`hosts/lenovo/battery.nix`](hosts/lenovo/battery.nix)
- <a id="idle-blank"></a>**Black out one OLED when idle, not power it off.**
  A quickshell of its own covers just that output in a black overlay after 3
  idle minutes, and the next key or pointer move uncovers it at once: no
  panel wake-up, no output reshuffle, no lock. Black OLED pixels are off, so
  it guards against burn-in like DPMS does. Idle inhibitors hold it off, so a
  playing video stays, and the waking key is swallowed rather than typed into
  a window you can't see.
  [`hosts/desktop/idle-blank.nix`](hosts/desktop/idle-blank.nix),
  [`hosts/desktop/idle-blank.qml`](hosts/desktop/idle-blank.qml)

### Secret management

- <a id="secrets"></a>**sops-nix in a public repo.** One encrypted file per
  host plus a shared one. Hosts decrypt with their SSH host key and you with
  an age key kept in Bitwarden, and a flake check fails on any plaintext.
  [`modules/core/secrets.nix`](modules/core/secrets.nix),
  [`.sops.yaml`](.sops.yaml),
  [`checks/default.nix`](checks/default.nix) ·
  [d16d4f7](https://github.com/HefKer/nixos-config/commit/d16d4f7),
  [f91c2ca](https://github.com/HefKer/nixos-config/commit/f91c2ca)
- <a id="direnv-secrets"></a>**Project secrets through direnv, not `.env`.**
  `secret_env VAR key` in a project's `.envrc` exports a sops secret from
  `/run/secrets` only inside that project, and errors when it's missing
  instead of leaving the variable empty. Each secret is declared only once its
  key exists in the sops file, so the build never breaks on one not added yet.
  [`modules/roles/workstation/development/packages.nix`](modules/roles/workstation/development/packages.nix),
  [`modules/roles/workstation/packages.nix`](modules/roles/workstation/packages.nix),
  [`lib/secrets.nix`](lib/secrets.nix)

## How this repo is wired

The rest is for me and for agents working in this repo.

### Config Structure

This repository is structured in a modularized format, with each directory serving a specific purpose:

**modules**: Reusable chunks of configuration that can be toggled on or off.

- `core` contains the baseline configuration that applies to every machine.
- `platforms` contains setup shared by a class of hardware (desktop, laptop, pi, server); each host picks exactly one, and several hosts may share it.
- `roles` contains configurations that apply to specific types of machines: workstation, and headless for a host administered over SSH.
  - Workstation is further split into sub-roles: development, gaming, local-ai and virtualization.

**hosts**: One directory per machine. `default.nix` picks the platform and roles and turns them on; the other files hold facts unique to that one machine, such as its disk layout and site-specific wifi profiles.

**lib**: Constants, secrets wiring, and the flake's package set generated from `pkgs/`.

**checks**: Tests `nix flake check` runs on top of evaluating every host: formatting (`nix fmt`) and the module conventions. `.githooks/pre-commit` runs them on every commit once enabled with `git config core.hooksPath .githooks`.

**scripts**: `check` runs `nix flake check` showing only its tail but keeping its exit code; `same-system` proves a refactor leaves every host's build unchanged; `link-drift` lists files in `$HOME` that would block Home Manager's links; `fhs-smoke` starts every bubblewrap sandbox in a host's build, so one that no longer sets up shows before a switch. `etc-file` prints a file from a host's built `/etc`. `prebuild` builds the main checkout's HEAD in the background, run by the git hooks. `share-links` prints a Worth stealing entry's GitHub URLs and flags what isn't pushed.

**homes**: Home Manager — the home layer. It *wires* dotfiles into `$HOME`; it does not hold them. Their content lives in the dotfiles root, [`dots/`](dots/), and packages stay at the system layer, in `modules`. See [Dotfiles](#dotfiles).

**templates**: Starting points for new projects (`nix flake new -t ~/nixos#python`, `#rust`, `#bare`), each with a devShell, a package and the agent docs. The `new-software` skill picks when a project is the right home (see `docs/adr/0010-where-new-software-goes.md`).

**secrets**: Secrets encrypted with sops-nix, one file per host plus a shared one; `.sops.yaml` at the root says which keys can read which file. See [Secrets](#secrets).

**.claude/skills**, **.out-of-scope**: Skills for AI coding agents working here (ticket and research workflows; a dotfiles package's own conventions sit in its `AGENTS.md`), and the requests I've decided against, with the reason.

**docs**: Notes to myself. Architecture decisions, research, and things I've learned along the way. `docs/agents/` documents the workflows I use with AI coding agents — including where issues live, which is the private `nixos-issues` repo rather than this one (see `docs/adr/0002-issues-live-in-a-separate-private-repo.md`).

### How it fits together

Every toggle in this flake is a custom option under the `custom.*` namespace — `custom.platform = "laptop"`, `custom.roles.workstation.development.enable`, and so on. Modules declare their options and keep their config behind `lib.mkIf`, so nothing takes effect until a host asks for it.

That makes `hosts/desktop/default.nix` and `hosts/lenovo/default.nix` the main files: they're the only place anything is switched on, so each one reads as a short description of what that machine actually is.

### Dotfiles

Application config — fish, niri, nvim, wezterm and the rest — is not built by the flake. It lives as ordinary hand-edited files in the dotfiles root, this repository's [`dots/`](dots/) at `~/nixos/dots` ([ADR-0012](docs/adr/0012-dotfiles-live-in-the-flakes-repo.md)). `homes/modules/dotfiles.nix` declares the **link set**: which paths under the dotfiles root appear where in `$HOME`, with a per-host layer on top of a shared one.

The links are **out-of-store symlinks**, deliberately. Editing a dotfile takes effect straight away, with no rebuild, and applications that rewrite their own config keep working. The cost is that `flake.lock` does not pin dotfile content, so a rollback restores the links but not the files they point at. Store copies were considered and rejected for machines I sit at — don't "fix" this by pointing the links at store copies. The reasoning is in [ADR-0001](docs/adr/0001-dotfiles-wired-by-home-manager-as-out-of-store-symlinks.md), and the vocabulary (dotfiles root, link set, write-back application, drift) in [GLOSSARY.md](GLOSSARY.md).

#### Bootstrapping a new machine

The flake declares Syncthing, so the files Syncthing carries, the application-written state in the dotfiles root among them, arrive **after** the first rebuild, not before it. In order:

1. Make the host a recipient (below).
2. Generate its Syncthing identity: `nix run nixpkgs#syncthing -- generate --home="$(mktemp -d)"` prints the device ID and writes `cert.pem` and `key.pem`. Put the two files in `secrets/<host>.yaml` as `syncthing-cert` and `syncthing-key` (`SOPS_AGE_KEY_CMD="rbw get sops-age-key" sops secrets/<host>.yaml`), then delete the directory.
3. Add the host to `peers` in `homes/modules/syncthing/table.nix`, with that device ID and its Tailscale address, and to the folder rows it should take. Commit.
4. Rebuild an existing peer, so it knows the new device.
5. Rebuild the new host. Syncthing starts, connects and pulls its folders.

The links resolve once the repository is at `~/nixos`: at once if that is where it was cloned (with Git LFS, for the wallpapers), otherwise when Syncthing delivers the folder. The flake check proves every link source is in the repository, but Nix cannot check where the checkout is. The links point outside the store, so the build succeeds and activation places them whether or not their targets exist. Until `~/nixos/dots` exists, every link dangles silently and the applications fail obscurely — starting with defaults or erroring on a config they can't read — rather than the rebuild failing loudly. If something looks unconfigured after a fresh install, check `ls -L ~/.config/<app>` first.

#### Making a new host a recipient

A new host must be able to read its secrets **before its first rebuild that needs one**, and Nix can't check this either: the build succeeds, then decryption fails at activation. From a machine that holds the user's age key:

1. Read the host's public key on the new host, which has no `ssh-to-age` yet: `nix run nixpkgs#ssh-to-age -- -i /etc/ssh/ssh_host_ed25519_key.pub`.
2. Add it to `.sops.yaml`, with a path rule for `secrets/<host>.yaml` and in the `secrets/shared.yaml` rule.
3. Create the host's own file: `echo '{}' > secrets/<host>.yaml && sops encrypt -i secrets/<host>.yaml`.
4. Re-encrypt the shared file for the new recipient list: `SOPS_AGE_KEY_CMD="rbw get sops-age-key" sops updatekeys secrets/shared.yaml`.
5. Commit, then run `nixos-rebuild` on the new host.

### Secrets

Secrets live in `secrets/` as ciphertext: `secrets/<host>.yaml` for one machine, `secrets/shared.yaml` for all of them. `modules/core/secrets.nix` imports sops-nix, which decrypts them at activation to `/run/secrets`, outside the Nix store. Each host decrypts with an age key derived from its SSH host key; the user is a recipient of everything through an age key kept in Bitwarden, so no machine's disk has to survive. Only secrets that can be rotated belong here, because git history keeps every encrypted version for good. The reasoning is in [ADR-0006](docs/adr/0006-secrets-are-sops-encrypted-in-the-public-repo.md).

Edit a file with `sops secrets/shared.yaml`: workstations export `SOPS_AGE_KEY_CMD="rbw get sops-age-key"` session-wide, so sops fetches the user's age key from Bitwarden. Then declare `sops.secrets.<name>` next to the module that consumes it. A secret whose key may not be in the file yet goes through `lib/secrets.nix` (the `secrets` module argument), which declares it only once the key exists, since sops-nix fails the build on a missing one. `nix flake check` fails on any file in `secrets/` that isn't encrypted.

### Sync

Syncthing runs as a home-manager user service on every workstation, from `homes/modules/syncthing/`. `table.nix` holds the peers and one row per folder naming the peers it is shared with; a host builds only the rows that include it, and only the devices those rows name. Devices and folders added through the web UI are deleted on the next start (`overrideDevices`, `overrideFolders`), so a new share is a new row.

A **personal folder** syncs everything except what `ignores.nix` excludes; an **app-state folder** (a row with `only`) syncs nothing but the paths it names. Every `.stignore` is generated whole, key material first and never deletable, and written by activation before the service starts, so a new host's first scan already has its rules. The reasoning is in [ADR-0007](docs/adr/0007-flake-generates-every-stignore.md), and the vocabulary (peer, hub, personal and app-state folder) in [GLOSSARY.md](GLOSSARY.md). Changing a rule takes a rebuild on each host; editing a `.stignore` by hand is overwritten.

Each host's identity (`cert.pem`, `key.pem`) is a sops secret, so its device ID survives a reinstall. Old versions of changed and deleted files are kept per folder under `~/.local/state/syncthing/versions/`.
