function nrb --description "nixos-rebuild boot from a ~/nixos checkout (default: the worktree \$PWD is in, else main)"
    __nixos_rebuild boot $argv
end
