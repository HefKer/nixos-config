function nrs --description "nixos-rebuild switch from a ~/nixos checkout (default: the worktree \$PWD is in, else main)"
    __nixos_rebuild switch $argv
end
