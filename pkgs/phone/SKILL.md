---
name: phone
description: "Reach and drive the user's Android phone over adb. Use when a task reads or changes something on the phone: its settings, apps, files, notifications or screen."
---

# Phone

## Connect

```sh
phone-connect
```

Run it once per session. `phone-connect` finds the phone (the tailnet's online Android peer, or `PHONE_HOST`; with no such peer, as when Proton VPN holds the phone's one VPN slot, the phone's Wi-Fi address as last seen, which answers only at home), pins adb to port 5555 until the next reboot (reachable off Wi-Fi from then on), and prints the serial. It also disconnects dead adb entries and the phone's other entries (other ports, its other address, adb's mDNS name), so every later plain `adb` call targets the phone. A healthy different device (USB, an emulator) stays: `phone-connect` then warns on stderr that plain `adb` is ambiguous, and only then each call needs `ANDROID_SERIAL=$(phone-connect)` or `adb -s`. Wireless debugging comes back without the user: Android restarts it on rejoining the home Wi-Fi, and the Tasker project `phone/automations/adb.prj.xml` toggles it once after each reboot, as soon as the phone is unlocked and on the home Wi-Fi. So when `phone-connect` exits non-zero, first check the phone is home and has been unlocked since its last reboot; only then ask the user to turn on Settings → Developer options → Wireless debugging, with the phone on Wi-Fi, and rerun it. Turning `adb_wifi_enabled` off restarts adbd and drops every adb session, the 5555 pin included until `phone-connect` reconnects; don't write it mid-errand. Pairing is already done; ask for a pairing code only when adb reports the device `unauthorized`.

## What needs the user's yes

The phone has no rollback, so act freely only where the step is easy to undo:

- **Free:** reading state, screenshots, UI dumps, toggles the user can flip back in one tap.
- **Ask first:** uninstalling, clearing app data, sending anything (SMS, calls, messages, posts), granting or revoking permissions, accessibility services, device admin, anything in Secure Folder or payment apps.

Change a setting only with `phone-set`, never `settings put` or `settings delete`: it records the value it replaced in the phone journal. Tell the user what changed and how to undo it.

## Reading state

Shell commands work with the screen off or locked.

- `dumpsys battery`, `dumpsys batterystats --charged` (per-UID drain; map a `u0aN` to its app as UID 10000+N via `pm list packages -U --user 0`).
- `dumpsys notification --noredact` (count `NotificationRecord` lines by `pkg=`), `dumpsys usagestats` (`lastTimeVisible` per package), `dumpsys package <pkg>`.
- `du -sk /sdcard/*`; the phone's toybox shell lacks GNU flags such as `sort -h`, so pipe output back and process it on the desktop.

## Context

Without adb, and with the phone out of reach, `phone-context` says what the phone last reported about itself: `power` (`plugged`, `unplugged`), `place` (`home`, `away`) and `dnd` (`off`, `priority`, `alarms`, `silence`).

- `phone-context` prints all three with how long each has held and when the phone was last heard; `phone-context place` prints one value.
- The phone reports on every change and every 15 minutes. After 45 minutes of silence (`--max-age SECONDS` to change it) the context is stale: a key prints `unknown` and the exit status is 1. Treat that as not knowing, never as `away`.
- The file is `~/.local/state/phone/context.tsv` on the host that runs phone automations, one line per key: key, value, since (when this host first heard that value), heard (the last report).
- The phone side is the Tasker project `phone/automations/context.prj.xml`. It posts to `http://desktop:8377/context`, where a socket unit on the tailnet address hands each post to `phone-context receive`. When that fails (Proton VPN holding the phone's VPN slot drops Tailscale), it posts to the desktop's LAN address with the token in the Tasker global `%ContextToken`, which only works at home; the `phone-context-lan` socket checks it against the sops secret `phone-context-token`. A refused post is logged in `journalctl --user -u 'phone-context@*' -u 'phone-context-lan@*'`.

## Settings

- Read with `adb shell settings list|get {global,secure,system} [key]`.
- Write with `phone-set {global,secure,system} <key> <value|--delete>`. It prints `old -> new` as read back from the phone, and exits non-zero when the phone holds something other than the value asked for.
- The phone journal is `~/.local/state/phone/journal.tsv`, one line per change: timestamp, namespace, key, old value, new value (`\t`, `\n` and `\\` escaped). To undo a change, `phone-set` the key back to its old value, or `--delete` it when the old value is `null` (the key was unset).
- Samsung's `system settings_change_history` names the last 10 keys changed through the Settings app, newest first: the quickest way to learn the key behind a toggle the user just flipped.
- Otherwise find a key by diffing: dump all three namespaces, flip the toggle (through the UI, or by asking), dump again, diff, flip it back.
- After a change, read the UI back to confirm the app picked it up. Screenshots are taken before display color filters (Eye comfort shield, grayscale), so those need the user's eyes.
- Services: `cmd notification set_dnd on|off`, `cmd wifi`, `cmd bluetooth_manager`, `cmd statusbar expand-settings|collapse`.

## Baseline

The phone baseline is `phone/baseline/default.nix` in the nixos repo: the settings worth holding, as Nix data.

- `phone-baseline --check` prints one line per setting that has drifted and changes nothing; a health probe on the desktop runs it, so drift arrives as a `phone-baseline` finding.
- `phone-baseline` brings each drifted setting back through `phone-set`, so every change is in the phone journal. Run it only in a session with the user, after showing them the `--check` output.
- A setting is either an exact value or `{ contains = [ ... ]; }`, for a comma list the phone also writes to (`icon_blacklist`): only missing entries count as drift, and applying appends them.
- Add a setting once the user wants it held, not because an errand changed it. Name no payment or health app (ADR 0009). The tools pick up an edit after the user's next switch.

## Alarms

Alarms live in NFC Alarm Clock (`com.nfcalarmclock`); Samsung Clock is not used for them.

```sh
phone-alarm [--label TEXT] [--days mon,tue,...] HH:MM...
phone-alarm --list
```

- `phone-alarm 07:30 08:00` sets two alarms that ring once, at the next 07:30 and 08:00; `--days` makes each ring once on every listed day's next HH:MM. It prints what it set, checked against the phone's alarm schedule, and needs the phone unlocked: the app adds an intent's alarm only once its screen shows.
- The app honours the intent's hour, minutes, label (`MESSAGE`), days and vibrate, and ignores `SKIP_UI`. Repeat and text-to-speech come from the app's default alarm (Settings → General → Default alarm), held at repeat off and text-to-speech off; so `--repeat` and `--tts` are refused with that message instead of being dropped. A weekly repeat is set by `--days`, then Repeat on in the alarm's card.
- `--list` prints only the enabled alarms' next rings, read from `dumpsys alarm`. The app offers no full list, labels or disabled alarms outside its screen, and no intent to remove an alarm: remove one by swiping its card sideways in the app.
- The app re-adds the alarm of the intent it holds on every resume, so `phone-alarm` ends by handing it a launcher intent. A hand-sent `SET_ALARM` needs the same, or a return through Recents adds the alarm again.

## Driving the screen

UI work needs the phone awake and unlocked. If `dumpsys window` shows `isKeyguardShowing=true`, ask the user to unlock it; the PIN stays with the user.

For a UI errand on a charging phone, run `adb shell svc power stayon true` once it is unlocked, so it stays awake between steps, and `svc power stayon false` when done; unplugged, stayon does nothing.

Every touch is grounded in a fresh UI dump: read the dump, act, dump again to confirm the screen moved where you meant. A swipe that doesn't register leaves you on the old screen, and a long-press then lands on whatever sits there.

- `adb exec-out uiautomator dump /dev/tty` prints the tree on one line; split it with `tr '>' '\n'` before grepping. `bounds` are in screen pixels (1440×3120), the same space `input` takes.
- `input tap X Y`, `input text 'a%sb'` (`%s` is a space), `input keyevent HOME|BACK|WAKEUP`.
- `input swipe X1 Y1 X2 Y2 350` changes launcher pages; durations under ~300 ms often register as nothing.
- `input swipe X Y X Y 1200` is a long-press; `input draganddrop X1 Y1 X2 Y2 2500` picks something up and moves it (an app from the drawer onto a homescreen).
- `am start -a android.intent.action.VIEW -d <url>` opens a link; `am start -a android.settings.<PAGE>_SETTINGS` jumps to a Settings page.
- `adb exec-out screencap -p | magick - -resize 40% shot.png`, then read the image; full size costs several times the context.
- The mobile-mcp tools, when loaded, wrap the same dump/tap/screenshot loop.

The launcher is Nova: it has no "add app" menu; an app reaches a homescreen by dragging it out of the drawer, which closes onto the page it was opened from.

## Apps and files

- `pm list packages [-3] --user 0`, `pm disable-user --user 0`, `pm enable`, `appops get|set`.
- `adb pull` / `adb push`, user storage under `/sdcard` (screenshots in `/sdcard/DCIM/Screenshots`).
- `scrcpy` mirrors the phone into a desktop window when the user wants to watch.

## Termux scripts

A phone automation that runs on the phone keeps its logic in a Termux script, `phone/termux/<name>.sh` in the nixos repo; Tasker holds only the trigger.

- **Add one:** write `phone/termux/<name>.sh` with the shebang its neighbours use and a name of lowercase letters, digits and `-`. It takes its data on stdin and no arguments, and prints one status line. `nix flake check` shellchecks it and runs `run.sh` against it.
- **Delivery:** the user's next switch on the desktop copies the scripts into the vault (`~/polaris/.polaris/termux/`), Syncthing carries them to the phone, and `run.sh` installs them into Termux's `~/.termux/tasker/` on the next call. adb reaches neither that directory nor Termux's shell, so a draft is tested by delivering it.
- **Call from Tasker:** Perform Task `Termux Script` (project `phone/automations/termux.prj.xml`) with `%par1` the name and `%par2` the stdin; it flashes the result and returns stdout. Every automation goes through this task, so `run.sh` stays the one place a name becomes a script.
- **Call from a host:** `adb shell am broadcast -a nixos.phone.TERMUX --es script selftest`, then read the result with `adb logcat -d -s TermuxCommand`. `selftest` reports battery, Wi-Fi and whether the delivered scripts are readable: run it first when a script misbehaves.

Gotchas: a Termux:API command hangs when the Termux:API app is missing, so wrap each in `timeout`; stdout lands in logcat, so print status, never the data; a script called without `%par2` reads the literal text `%par2` on stdin.

## Gotchas

- `enabled=4` (disabled-until-used) in `dumpsys package` is Samsung putting an unused app to sleep, not the user disabling it; `pm list packages -d` lists these too. Leave them alone.
- Secure Folder is user 150 and Knox refuses the shell; pass `--user 0` to `pm` and `cmd package` so calls skip it.
- No root: anything needing it (`/data`, other apps' files, system partitions) is out of reach.
