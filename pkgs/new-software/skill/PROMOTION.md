# Promotion

A loose script becomes a flake package once it gains a dependency, a test or a second file.

1. **Move** it with `git mv dots/scripts/<name> pkgs/<name>/<name>.sh`, so its history follows, and drop the shebang (`writeShellApplication` writes its own).
2. **Package** it per [`FLAKE-PACKAGE.md`](FLAKE-PACKAGE.md): `default.nix` with the new dependency in `runtimeInputs`, `tests.nix`, the check, the install, the Worth stealing entry.
3. **Unlink**: remove its entry from `homes/modules/dotfiles.nix`, from both hosts' `expectedLinks` in `checks/default.nix`, and its mention in `dots/README.md`'s `scripts` row.

Done when `nix flake check` passes. The user then runs `nixos-rebuild switch`: the `~/.local/bin` link goes, and the packaged command takes its place on `PATH`.
