# Shared body of nrs/nrb: nixos-rebuild <action> from a ~/nixos checkout.
# Usage: __nixos_rebuild <switch|boot> [worktree[#host]] [nixos-rebuild args...]
# With no worktree, builds the one $PWD is in, else main (~/nixos itself).
# Evaluates and builds as you, sharing the eval cache with scripts/prebuild; only activation is root.
function __nixos_rebuild
    set -l action $argv[1]
    set -e argv[1]

    set -l target
    if set -q argv[1]; and not string match -q -- '-*' $argv[1]
        set target $argv[1]
        set -e argv[1]
    end

    # nixos-rebuild picks the flake's attribute from the hostname; #host targets another.
    set -l parts (string split -m1 '#' -- $target)
    set -l flake (__nixos_dir $parts[1]); or return
    set -q parts[2]; and set flake $flake#$parts[2]

    set -l cmd nixos-rebuild $action --sudo --flake $flake $argv
    echo (set_color --bold)(string escape -- $cmd | string join ' ')(set_color normal) >&2
    # Asks for the password now, not after the build, and logs the run; a failure notifies with a button for Claude.
    ~/nixos/dots/scripts/rebuild run $cmd
end
