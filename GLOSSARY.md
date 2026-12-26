# NixOS Configuration

A Nix flake that builds two machines, `desktop` and `lenovo`, and wires the
user's home directory. This glossary fixes the vocabulary for how system
configuration, user configuration, and hand-edited dotfiles relate, and for
what the dotfiles themselves hold: binds, the prompt pane, the quick run and
editor habits.

## Language

### Configuration layers

**System layer**:
Configuration owned by NixOS — anything outside `$HOME` or needed before login.
Hardware, services, bootloader, installed packages.

**Home layer**:
Configuration owned by home-manager for a single user: the contents of `$HOME`.
Evaluated as part of the system build, not activated separately.
_Avoid_: user layer, HM layer

**Core**:
Configuration every host receives, including a headless server. Anything only a
machine with a person sitting at it needs does not belong here.
_Avoid_: base, common, default

**Platform**:
A class of hardware that one or more hosts run on, such as a laptop or a
Raspberry Pi. Facts unique to a single machine belong to its host, not its
platform.
_Avoid_: machine, hardware profile

**Role**:
A named kind of machine, such as a workstation, switched on by a host as a
whole. Roles are the unit of "what kind of machine is this".

**Sub-role**:
A narrower kind of use that only makes sense on top of a parent role, such as
gaming on a workstation.
_Avoid_: use case, profile, feature

**Subsystem**:
The part of the operating system a piece of configuration drives, such as
audio, input, display, or boot. Configuration is grouped by subsystem within a
layer; applications are not subsystems.
_Avoid_: concern, area, topic

**Host**:
A single named machine built from this flake: one platform plus the roles it
takes on. The only place capabilities are switched on.
_Avoid_: node, box, device

**Agentspace**:
A host of its own where agents may run at full load, drive a graphical session
and break configurations, without touching the session the user is working in.
Never the hub. Agents there still run in an agent box.
_Avoid_: dev server, dev box, build box

**Agent box**:
One confined run of one agent on its own clone of a repo, with a home of its
own, no credentials, and no network beyond the model endpoint unless asked for.
It confines a run, not a machine: a host is never a box.
_Avoid_: sandbox (the Nix build sandbox and Claude's `/sandbox` are other things), container, jail

### Dotfiles

**Dotfile**:
An application config file authored by hand in its own native format, kept in
the repository but not evaluated by the flake. Distinct from configuration that
Nix generates.

**Dotfiles root**:
The directory holding every dotfile. Referred to as an absolute string, never a
Nix path literal, so that it stays outside the Nix store.
_Avoid_: dots dir, dotfiles repo

**Link set**:
The declared mapping from dotfiles-root-relative sources to targets in `$HOME`.
Composed in layers, where a later layer replaces an earlier entry for the same
target.
_Avoid_: file list, mappings

**Canonical name**:
The target filename an application actually reads, when several interchangeable
variants of a file exist side by side and one is chosen. The mechanism by which
configuration varies per host without being generated. It is linked file-level,
beside the application's directory link rather than inside it, since a link cannot
be placed inside a linked directory; niri's per-host file is the case.

**Out-of-store symlink**:
A link whose chain terminates at a path inside `$HOME` rather than in the Nix
store, leaving the file editable without a rebuild.
_Avoid_: mutable link, live link

**Store copy**:
The opposite treatment: the file is interned into the Nix store and the target
is read-only, so changing it requires a rebuild. Reproducible, and correct for
machines that are deployed to rather than edited on.

**Write-back application**:
An application that rewrites its own configuration file at runtime, typically by
writing a temporary file and renaming it over the target. The rename destroys a
file-level symlink, which is why such applications are linked at directory
granularity. An application that writes its config in place, through the link,
is not one: herdr does so, and is linked file-level. Nor is one that resolves the
link and renames over its destination, as git does. Either may then be linked file-level
where its directory holds runtime state.
_Avoid_: stateful app, self-modifying config

**Drift**:
Divergence between what is declared and what is actually there. Splits into
*content drift* (tracked files changed but uncommitted), *link drift* (a managed
target is no longer the link that was placed) and *baseline drift* (the phone no
longer holds its phone baseline).

### Sync

**Peer**:
A device that shares synced folders. Every host that syncs is a peer, but a peer
need not be a host: the phone is one and is not built from this flake.
_Avoid_: node, client

**Hub**:
The one always-on host that holds the household's storage and services. It is
also the peer the others sync through, so two peers need not be online together.
_Avoid_: always-on server, sync server, central node

**Personal folder**:
A synced folder of files the user authors or keeps. Everything syncs except what
is excluded.
_Avoid_: data folder

**App-state folder**:
A synced folder an application writes. Nothing syncs except what is named.
_Avoid_: config folder

**Bulk store**:
Files held once, on the hub, and reached from other hosts on demand. No peer
holds a copy.
_Avoid_: archive, share, NAS

### Keyboards

**Digital feature**:
A keyboard behaviour expressible as a mapping from key events to key events,
such as a remap, a mod-tap, or a layer. Works the same on any keyboard, so it is
owned by the remapper rather than by any one keyboard's firmware.
_Avoid_: software feature, macro

**Onboard feature**:
A keyboard behaviour only the keyboard's own firmware can provide: anything
depending on how far a key is pressed, such as rapid trigger or a per-key
actuation point, and commands to the keyboard itself, such as switching between
its stored profiles. Stays in the firmware.
_Avoid_: analog feature, hardware feature, firmware feature

**Remapper**:
The single owner of every digital feature, applied to every keyboard on a
workstation except those whose output it would corrupt, such as a chording
keyboard.
_Avoid_: keyboard daemon, key mapper

**Symbol layer**:
The remapper layer that puts hard-to-reach symbols, such as brackets, braces,
backtick and pipe, under the left hand while the right thumb holds it.
_Avoid_: sym layer, punctuation layer

**Passthrough layer**:
The remapper layer in which every key is stock, but for the Wooting's thumb
keys, for a game that needs keys unprocessed (osu). Switched on while such a
game has focus.
_Avoid_: game mode, bypass

**Game layer**:
The remapper layer for every other game: stock keys plus arrows on the
right-hand modifier cluster. Switched on while a game has focus. Distinct from
the passthrough layer, which changes nothing but those thumb keys.
_Avoid_: gaming layer, passthrough

### Secrets

**Secret**:
A value whose disclosure grants access, such as a password or an API key. Never
present in the Nix store in plaintext; configuration refers to it only by the
path where it appears at runtime.
_Avoid_: credential, env file

**Recipient**:
A key that can decrypt a given secret: the host that consumes it, plus the
user's own. Being a recipient is what authorises a host to read a secret.
_Avoid_: reader, owner

**Profile**:
What a configuration reveals about a setup without granting access to it, such
as which services run or which provider holds the backups. Publishing it is
accepted; publishing a secret in plaintext is not.
_Avoid_: metadata, fingerprint

### Phone

**Phone**:
The user's Android phone, named by its role rather than its model. A peer, not
a host: nothing builds it, so it is changed from outside, by hand, by agents,
or by scripts.
_Avoid_: device, mobile, handset

**Phone errand**:
A one-off job an agent does on the phone at the user's request, with the user
present to approve anything hard to undo.
_Avoid_: phone task, phone job

**Phone automation**:
A recurring job touching the phone that runs unattended on a trigger or
schedule. It runs on the phone when its trigger lives there or it must work
while the user is away, and on a host when it needs a host's files, compute or
agents. Unattended, it only reads and notifies, unless its changes are fixed and
were reviewed in advance.
_Avoid_: phone script, routine, macro

**Termux script**:
A shell script in `phone/termux/` that a phone automation running on the phone
calls by name. It holds the automation's logic, so that logic is reviewed and
tested in this repo; Tasker keeps only the trigger.
_Avoid_: Tasker script, phone-side script

**Phone baseline**:
The settings and apps the user wants held on the phone, reapplied on demand.
The closest the phone gets to configuration, but nothing builds it, and drift
from it is only corrected when it is reapplied.
_Avoid_: phone config, phone profile

**Phone journal**:
The record of every change an agent makes to the phone, each with the value it
replaced, so any of them can be undone after the session that made it is gone.
_Avoid_: change log, history

**Phone context**:
What the phone reports about its surroundings to the host that runs phone
automations: whether it is on power, on the home Wi-Fi, and its Do Not Disturb
mode. The host keeps only the latest report and when it heard it, and the
context counts as unknown once the phone has been silent too long.
_Avoid_: phone state, presence, phone status

### Health

**Probe**:
A periodic check for one class of silent breakage, such as link drift or a
sync-conflict file. Reports nothing when all is well.
_Avoid_: health check, monitor, test

**Finding**:
One instance of breakage a probe reports, open until a later run no longer
reports it.
_Avoid_: alert, warning, issue

### Herdr

**Herdr session**:
One herdr server and everything it holds, attached to by name. Each is one
context the user works in independently of the others, such as work or this
configuration; a single ticket never gets its own. Sessions do not see each
other's spaces.
_Avoid_: session (bare), server

**Space**:
The tabs for one repo or worktree inside a herdr session, shown as one row in
herdr's sidebar. Which space a tab belongs to follows from its directory, not
from where the user put it; work outside any repo shares one catch-all space.
"Workspace" is niri's term and is not used for this.
_Avoid_: workspace, project

**Stale tab**:
A tab whose agent is done and seen, that the user has left untouched for
days and that holds nothing else alive. It is marked before it is closed, and
closing it loses nothing: its Claude session can be resumed.
_Avoid_: dead tab, old tab

**Tab label**:
What a tab shows in herdr's tab bar: its position, then a name of a word or
two for what its agent is working on now. Short so many fit to a row; the
agent's full title stays in the sidebar and goto, where tabs are found.
_Avoid_: tab title, tab name

**Claude session**:
One conversation with Claude, resumable by its id under the account that holds
it. It outlives the pane it ran in.
_Avoid_: session (bare), chat

### Claude

**Account**:
One Claude login and the config dir that holds it: credentials, project trust,
permission state and session history, none of it shared. Configuration Claude
only reads is shared into the second account's dir as a link set;
`settings.json`, which Claude rewrites (a write-back application at file
granularity), is a real file merged in at each launch. The main account is
`~/.claude`, the second, hulio, `~/.claude-hulio`.
_Avoid_: profile, login, user

### Desktop actions

**Repeatable action**:
A desktop action that records how to replay itself, so the repeat key can run it
again without its menu. The replay is the action's own choice, not necessarily
the command that started it.
_Avoid_: macro, last command

**Held volume**:
The level and mute state set for a window's audio, kept while the window plays
nothing and given to every stream it starts until the window closes.
_Avoid_: pending volume, window volume

**Alarm**:
A time the user asked to be rung at. It rings on every workstation, and once
it has rung it is gone.
_Avoid_: reminder

**Timer**:
An alarm set as a duration from now rather than a time of day.
_Avoid_: countdown

**Repeating alarm**:
An alarm that rings at the same time on chosen days of the week and stays
after ringing. Removing it ends the series; snoozing it delays only the ring
going off now; skipping it silences only its next ring.
_Avoid_: recurring alarm, schedule

**Cancelled alarm**:
A one-time alarm set by a job, such as one before a calendar event, that the
user removed before it rang. It never rings, and until its time has passed the
job can't set it again.
_Avoid_: tombstone, skipped alarm

### Attention

**Notification**:
A message that informs the user. It may pop up and stays in the notification
center, but nothing waits on it.
_Avoid_: alert, ping

**Toast**:
A brief message under the bar that disappears by itself after about a second.
It needs no click or dismissal and is not kept anywhere afterwards.
_Avoid_: notification, popup

**Attention item**:
Something waiting on an action from the user, such as a blocked agent, a
finished agent, a long shell command that finished unseen, or a message that
needs a reply. A notification may produce
one; most do not. It stays until handled, and leaving it unhandled puts it
back in the queue.
_Avoid_: notification, task, todo

**Conversation**:
Where third-party messages arrive together: a Discord channel, group chat or
direct message, or a phone notification's app and title. Its open messages
share one attention item, however many people wrote them.
_Avoid_: thread, chat

**Attention queue**:
Every open attention item, ranked by how much each one needs the user. A
blocked agent outranks a finished one, and a finished command sits with
finished agents, a failed one first, and seen agents last; within a rank the
oldest comes first, and a skipped item goes behind its peers.
_Avoid_: inbox, notification list

**Handled**:
An attention item the user has dealt with. A blocked agent is handled once it
is no longer blocked; a finished agent once the user has given it a new
prompt or its tab has closed. A conversation's messages are handled
together once the user goes to it; a finished command once the user goes to
it or looks at its pane. Watching or leaving an agent does not handle it.
_Avoid_: dismissed, seen, read

**Seen**:
A finished agent the user has watched for a few seconds but not yet handled.
It stays in the attention queue behind the finished items not yet seen, and
the bar's count leaves it out.
_Avoid_: read, handled

### Audio

**Soundboard mic**:
The microphone that voice chat records: the user's voice with soundboard
sounds mixed in. It is never the default microphone, so an app has to be
pointed at it.
_Avoid_: virtual mic

**Mic voice**:
A named effect that changes how the user's voice sounds on the soundboard
mic, such as a bad webcam microphone or a lower pitch. At most one is active;
with none, the voice is normal. Soundboard sounds are never changed by it.
_Avoid_: voice changer, filter, preset

**Dictation**:
Speech turned into text and typed at the cursor, as if the user had typed it.
_Avoid_: transcription, speech-to-text, STT

**Refined dictation**:
Dictation spoken while thinking aloud, typed rewritten as concise prose in the
user's own voice: false starts and filler gone, points regrouped, none dropped
and none added. Plain Dictation only fixes misheard words.
_Avoid_: polished take, summary, rewrite

**Spoken command**:
A phrase the user says to run an action instead of having it typed. It has
its own trigger, so speech meant for dictation never runs anything, and a
phrase matching no command does nothing.
_Avoid_: voice command, voice macro

### Browser proxy

**Direct list**:
The sites the browser reaches without going through Proton VPN, kept by hand in
the dotfiles. Every other site goes through the tunnel.
_Avoid_: exceptions, bypass list, whitelist

**Blocked on the exit**:
A site that fails through the Proton VPN server but loads when reached directly,
because the server's address is refused, geo-fenced or misrouted there. The
remedy is the direct list. A site that fails both ways is down, not blocked.
_Avoid_: proxy break, VPN-blocked

### Binds

**Bind**:
A pairing of a trigger with the action it runs, within one scope.
_Avoid_: binding, keybind, keybinding, shortcut, hotkey

**Trigger**:
What is pressed to fire a bind: a combo, a chord, or a sequence.
_Avoid_: key, shortcut

**Action**:
What a bind runs once its trigger completes.
_Avoid_: command, function

**Combo**:
Modifiers held with one other key, such as `Super+Shift+H`.
_Avoid_: chord, shortcut

**Chord**:
Several non-modifier keys pressed together, as on a chording keyboard.
_Avoid_: combo

**Sequence**:
Triggers pressed one after another, such as `e b h`.
_Avoid_: chord, key sequence

**Prefix**:
Any trigger in a sequence other than the last, such as a multiplexer's.

**Leader**:
A prefix set aside as the user's own namespace within a scope.
_Avoid_: prefix (for the user's own)

**Scope**:
One level of the stack that receives keys, such as the remapper, the
window manager, a multiplexer, an app, or a mode within an app. Each scope
consumes only the triggers it claims and passes the rest through.
_Avoid_: context, layer (that is a configuration layer or a remapper layer)

**Group**:
A prefix that names a domain rather than an action, such as `e` for external.
A group letter names the same domain in every scope; what follows it is local
to the scope.
_Avoid_: verb, category, submenu

**Overlap**:
One trigger running different actions in two scopes the user switches between,
or one group letter naming different domains. A typed command sharing letters
with a sequence, like the shell's `cd`, is not an overlap.
_Avoid_: conflict (that is two binds on one trigger within a scope)

**Alias**:
A short typed name for a target, such as `yt` for YouTube, shared by every
scope that takes aliases (quickmarks, search keywords). One alias names one
target; a collision goes to the target used more, and the other is suffixed.
_Avoid_: quickmark (one scope's kind of alias), shortcut, keyword

**Rung**:
How reachable an action is, from fastest to slowest: a combo or chord, a
mnemonic sequence, search, a menu. An action earns a rung by how often it is
used, or by being needed mid-task; search is the floor every action reaches.
_Avoid_: tier, level

**Bind palette**:
One fuzzy search over every scope's binds, showing each trigger beside its
action so that searching teaches the bind.
_Avoid_: command palette (one app's own), cheatsheet

**Go palette**:
One search over every destination, beside the apps in the shell's launcher.
Choosing a destination goes to it: focused if it is already open, opened if
not.
_Avoid_: system switcher, switcher (the multiplexer's), launcher (the shell's)

**Destination**:
A place to go to rather than an action to run: a site, a chat, a project's
agent. It has no trigger of its own, which is what keeps it out of the bind
palette.
_Avoid_: target, entry, bookmark (one browser's own)

**Desktop leader**:
The window manager's leader: the multiplexer's prefix raised one scope.
It holds rare desktop actions, and app actions reachable over the app's IPC.
_Avoid_: global leader, universal leader

**Shell bind**:
A bind whose action belongs to the desktop shell (launcher, clipboard,
notifications, media, volume, lock) rather than to the window manager. Owned
and edited by the shell; window-manager binds and personal binds are owned by
the user's own config. The command shell's binds are not shell binds: they
belong to the command shell's own scope.
_Avoid_: DMS bind, system bind

**Summon**:
Bringing a specific app to focus from anywhere: its most recently focused
window on the first press, the next of its windows on each repeat, a new one
if none is open. Distinct from spawning, which always opens a new window.
_Avoid_: launch, focus-or-spawn

### Prompt pane

**Prompt pane**:
The editor pane opened over a Claude agent's pane, for writing to that agent
while reading its replies.
_Avoid_: prompt editor, nvim-claude, nvim-claude pane

**Draft**:
Text typed but not yet sent: a prompt in the prompt pane, or an idea in a
project's backlog capture. Kept across crashes, one per agent pane or per project, until it is
sent, filed or discarded.
_Avoid_: prompt (for the unsent text), buffer, saved input

**Reply**:
What Claude wrote between two of your prompts, shown above the draft.

**Command queue**:
The slash commands leading a draft, each sent on its own and finished before
the next, ahead of the prose that follows them. A command directly followed by
text takes that text as its arguments.
_Avoid_: message queue

**Pending call**:
The tool call Claude is blocked on, asking your permission or an answer. The
prompt pane shows it in place of the reply and answers its dialog.

**Hand-off**:
The prompt pane giving focus to Claude's own pane for a dialog only it answers,
and taking it back once the dialog is answered. A command queue pauses for it.

**Stash**:
The Claude sessions set aside to come back to, each with an optional note and
its draft, kept per machine. Stashing marks a session, or marks it and closes
its agent; resuming one takes it off the stash.
_Avoid_: bookmark, saved session

### Quick run

**Quick run**:
The floating terminal summoned from anywhere to run one command. One at a
time; while its command runs it can be hidden and brought back.
_Avoid_: quick terminal, quick-run window

**Saved command**:
A named command line kept in the repo for the quick run to fill in on demand,
for commands too rare to earn a shell function or abbreviation.
_Avoid_: favorite, bookmark, snippet

### Habits

**Habit capture**:
An entry recording a moment in nvim where a better way probably existed: the
keys pressed, the text before and after, and a note on what was intended.
_Avoid_: capture (the tracker's `capture` label means a quickly jotted issue)

**Vim inbox**:
The vault note collecting habit captures until each is answered with the
idiomatic way and moved to the drills.

### Software placement

**Project**:
Software with a repo of its own, kept in the user's dev directory. It is
software that isn't about the user's machines, or carries a build, versions
or release cadence of its own. A project the hosts use is consumed as a flake
input.
_Avoid_: app, repo

**Flake package**:
The user's own tool, built and installed by this flake, because it is coupled
to the user's setup. It stays one however large it grows.
_Avoid_: script, tool

**Loose script**:
A single-file executable kept in the dotfiles root and linked live, so it is
edited without a rebuild. It has no dependencies beyond what is installed and
no tests.
_Avoid_: helper, util

**Promotion**:
A loose script becoming a flake package, once it needs a dependency, a test or
a second file.

**Graduation**:
A flake package or loose script becoming a project, keeping its history.
Distinct from promotion, which never leaves the flake.

**Capture repo**:
A private repo, holding only issues, kept beside a public project so ideas can
be captured into it unfiltered. Only capture-heavy public projects have one;
every other project keeps its issues on its own repo.
_Avoid_: issues repo, inbox

### Mods

**Own mod**:
A mod the user wrote, for any program that loads others' code into itself: a
game, or Discord through Vencord. Starts out personal; publishing is a later step.
_Avoid_: custom mod, homemade mod

**Installed mod**:
A mod someone else wrote. Its code isn't changed here, only its settings and
binds.
_Avoid_: third-party mod, external mod

**Mod menu**:
The one menu in a game that lists mod actions by name, opened with the
**leader**. For what is used rarely.
_Avoid_: action menu, hotkey menu

**Quick panel**:
A menu of a game's own actions or items that the user filled and picks from by
position, opened with its own bind. For what is used constantly.
_Avoid_: radial, wheel, hotbar

**Settings manager**:
A mod whose job is changing other mods' settings from inside the program, either
by reading their settings files or by having them opt in.
_Avoid_: config menu, mod menu (that lists actions)

### Game mods

**Mod list**:
A game's declared mods, each tagged with the side that needs it and its type.
_Avoid_: modpack, load order, profile

**Mod selection**:
A named choice of sides, types and at most one **playthrough** from a game's
**mod list**, picked when the game is launched. A game has one or more, one of
them its default unless it is a **loader-selected game**; launching vanilla
needs none. Each keeps its own saves and
load order, apart from the other selections and from vanilla.
_Avoid_: profile, active set

**Loader-selected game**:
A game whose own mod loader picks the mods at each launch from outside the
install, leaving the install untouched, so each **mod selection** becomes one
of that loader's **loader profiles**. Steam's Play launches it vanilla.
_Avoid_: me3 game, unmanaged game

**Loader profile**:
The file a **loader-selected game**'s loader reads to know which mods one
**mod selection** loads. It is generated from the selection, never written by
hand.
_Avoid_: mod profile, preset

**Mod settings**:
What the user chose for a mod, whether edited in a file or on its settings
screen. In a game, each **mod selection** keeps its own unless the mod stores
them where all share them, and they outlive an uninstall of the game.
_Avoid_: config, preferences

**Mod state**:
What a mod remembers by itself as it is used, such as the recipes hidden so far.
Losing it makes the mod forget, never misbehave.
_Avoid_: mod data, save data

**Game config**:
Files the game itself writes in its Proton prefix to remember its own options
(graphics, controls), shared by every **mod selection** and vanilla. A mod list's
`config` globs name them for the mod backup; an uninstall deletes them.
_Avoid_: mod settings

**Playthrough**:
A standalone group of mods for one way of playing a game, which replaces the
other content-type mods and isn't stacked with another playthrough. One
playthrough can build on another by sharing its mods.
_Avoid_: modpack, preset

**Hold**:
A mod build kept out of the game because it is broken. It lapses once the mod
moves to another build, and every mod that requires the held one follows it.
_Avoid_: block, disable, pin

**Permanent mod**:
A mod whose removal costs a world something it holds, such as its buildings. A
**hold** can't drop it; it goes only when its entry is removed on purpose.
_Avoid_: locked, required, essential mod

**Test mark**:
The record on a **mod list** entry that one exact file launched clean on one
game build, and whether the user also saw it work in game. A new file or a new
**verified build** clears it.
_Avoid_: status, confirmation

**Load test**:
A run of one **mod selection** as far as the main menu, on a screen nobody sees
and on throwaway copies of its saves and settings, to tell whether its mods
load. Passing earns a **test mark** that says it wasn't played.
_Avoid_: smoke test, dry run

**Paused selection**:
A **mod selection** that launches vanilla for a stated reason while the game's
others keep their mods, usually waiting on a broken **permanent mod**.
_Avoid_: held selection, disabled selection

**Override**:
One mod's file replacing another mod's copy of the same file, allowed only where
the **mod list** declares it for that pair; any other clash is an error.
_Avoid_: overwrite, priority, load order

**Verified build**:
The game build a **mod list** was last checked against. When the installed game
has moved to another build, the game launches vanilla until the list is checked
again, unless one launch is told to ignore it.
_Avoid_: pinned version, supported patch
