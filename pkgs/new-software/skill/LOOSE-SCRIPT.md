# Loose script

The file and its link land in one commit in `~/nixos`.

1. **Script**: `dots/scripts/<name>`, executable, with a shebang. It calls only what is already installed. `git add` it: the dotfiles check sees only tracked files.
2. **Link**: add to the link set in `homes/modules/dotfiles.nix`, in order beside the other scripts:

   ```nix
   {
     source = "scripts/<name>";
     target = ".local/bin/<name>";
   }
   ```

   and to both hosts' `expectedLinks` in `checks/default.nix`: `".local/bin/<name>" = "scripts/<name>";`.
3. **Document**: name it in the `scripts` row of `dots/README.md`'s Packages table, with what it does.
4. **Commit** the script, the link and the README row together.

Done when `nix flake check` passes (the dotfiles check confirms the link) and the script runs by its path. The user then runs `nixos-rebuild switch` once; from then on the script is on `PATH` and edits apply without a rebuild.
