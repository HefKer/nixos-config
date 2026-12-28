# A rebuild without a password

Rebuilding asks for the sudo password every time. The launcher's Rebuild System
entry (`dots/scripts/rebuild`) opens a terminal at that prompt; nothing skips it.

## Why this is out of scope

A `NOPASSWD` rule for `nixos-rebuild` would do it, but the flake it builds is
owned by the user, so the rule makes root available to anything running as the
user: a compromised program, or an agent following injected instructions, edits
the flake and rebuilds. The password prompt is the one step in that path a
person has to take. sudo's `timestamp_type=global` opens the same path for a few
minutes after each password.

A hardware key touch through PAM would keep that step without the typing
(HefKer/nixos-issues#331).

## What changed

This file used to reject the launcher entry too, since the quick terminal asks
for the password once per run of rebuilds and a fresh terminal asks every time.
The sudo log on 2026-12-28 showed runs are rare: of the last 30 rebuilds, one
came within 5 minutes of another in the same terminal.

## Prior requests

- HefKer/nixos-issues#326: "add bind to rebuild switch system"
