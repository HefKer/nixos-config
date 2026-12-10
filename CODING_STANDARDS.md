# Coding standards

Read at review time. `nix flake check` (the `checks/` directory) already enforces formatting,
where `custom.*` gets switched on, plain host files, `consts` over literals, and one-line
comments: run it rather than re-checking those by eye. The rules below are the judgement calls
no check can make.

## Layering

- New config sits in the right layer, per the Core / Platform / Role / Sub-role / Subsystem
  terms in `GLOSSARY.md` and `docs/adr/0004-module-tree-layers-and-subsystems.md`. Core is what a
  headless server would also want; a hardware fact belongs to the platform; a fact true of one
  machine only belongs in its host directory.
- Options live under `custom.*`, with config gated behind `lib.mkIf`. `mkEnableOption` is the
  default form; the enums are `custom.platform` and the home layer's `custom.home.dotfiles.host`.
  Roles and sub-roles get one switch each, never one per file.

## Behavior

- A change described as behavior-neutral (a move, rename or split) carries `scripts/same-system`
  output showing each host `identical`, or a reorder with matching sorted lists. Any other
  difference is one the ticket asked for, named in the commit or the hand-back.
- An existing host's `system.stateVersion` never changes. It records the release the machine was
  installed with, not the release it runs.
- A desktop action invoked from a bind, when added or changed, becomes a **repeatable action**
  (`GLOSSARY.md`): when it completes it runs `repeat record CMD ARG...` with its replay, by bare
  command name and menu-free, and a cancel records nothing. If it shouldn't be repeated, a
  comment beside its bind says why.
- A user unit Home Manager starts or restarts on switch finishes in seconds. One that waits on
  the network, a lock or a device runs from a timer or path unit, or carries
  `X-SwitchMethod = "keep-old"`, so it can't time out the activation.
- A NixOS unit's PATH is its `path` plus coreutils, findutils, grep, sed and systemd, so a unit whose
  program shells out lists the shell and every other command it runs, e.g. `path = [ pkgs.bash ]`.

## Docs and comments

- A change that moves or renames a file updates every doc naming the old path (`README.md`,
  `GLOSSARY.md`, `AGENTS.md`, `docs/agents/`) in the same branch. ADRs are historical
  records and keep their original paths.
- Code comments are only for a non-obvious invariant or gotcha. The explanation of a
  change belongs in the commit message and the chat, not the file.
