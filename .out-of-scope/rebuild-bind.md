# A bind that rebuilds the system

There is no key or launcher entry that runs `nixos-rebuild switch`. Rebuilds are
typed (`nrs`, `nrb`) in the quick terminal.

## Why this is out of scope

A rebuild needs root, and sudo asks for the password on a terminal. That leaves
two ways to build a bind, and neither is worth having:

- **Keep the password.** The bind opens a terminal running `nrs`. sudo remembers
  the password per terminal, so a new terminal per rebuild asks every time. The
  quick terminal is one long-lived terminal, where a run of test rebuilds asks
  once; the bind would be slower than what it replaces.
- **Drop the password** with a `NOPASSWD` rule for `nixos-rebuild`. The flake it
  builds is owned by the user, so the rule makes root available to anything
  running as the user: a compromised program, or an agent following injected
  instructions, edits the flake and rebuilds. The password prompt is the one
  step in that path a person has to take.

Reopen this if rebuilds stop needing a typed password for another reason (a
hardware key touch through PAM, for instance), since then a bind costs nothing.

## Prior requests

- HefKer/nixos-issues#326: "add bind to rebuild switch system"
