# Triage Labels

The skills speak in terms of five canonical triage roles. This file maps those roles to the
label strings used in this repo's tracker. They are identical — the labels exist in
`HefKer/nixos-issues` under their canonical names.

| Role in mattpocock/skills | Label in our tracker | Meaning                                  |
| ------------------------- | -------------------- | ---------------------------------------- |
| `needs-triage`            | `needs-triage`       | Maintainer needs to evaluate this issue  |
| `needs-info`              | `needs-info`         | Waiting on reporter for more information |
| `ready-for-agent`         | `ready-for-agent`    | Fully specified, ready for an AFK agent  |
| `ready-for-human`         | `ready-for-human`    | Requires human implementation            |
| `wontfix`                 | `wontfix`            | Will not be actioned                     |

When a skill mentions a role ("apply the AFK-ready triage label"), use the label string from
the right-hand column.

## `capture` comes off at triage

`capture` marks a raw idea from backlog quick capture that nobody has reviewed. Remove it in
the same edit that gives the issue any state other than `needs-triage`, or closes it.

## Area labels

Area labels (`agents`, `nvim`, `homelab`, …) say what part of the setup an issue is about; their
descriptions on GitHub define them. They stack, and `dots` is only for dotfiles no narrower
label covers. `area-label` adds them hourly from Jev's answers to an issue with none, except one
whose title is about security or privacy, which it never sends to TypeSafe. At triage, give an
issue still without one the labels that fit, or leave it with none if no area does.
