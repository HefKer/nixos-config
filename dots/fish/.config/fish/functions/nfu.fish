function nfu --description "nix flake update in a ~/nixos worktree (the one \$PWD is in, else main), then scripts/fhs-smoke on the result"
    # Updates often break a bubblewrap app (nvidia, roughly monthly); fhs-smoke builds
    # the updated system without switching and starts every sandbox to show it first.
    set -l root ~/nixos
    set -l here (string replace -rf '^'(string escape --style=regex -- $root)'/([^/]+)(/.*)?$' '$1' -- $PWD)
    set -l tree main
    if test -n "$here"; and contains -- $here (__nixos_worktrees)
        set tree $here
    end
    set -l dir $root/$tree
    echo (set_color --bold)"nix flake update $argv in $dir, then scripts/fhs-smoke"(set_color normal) >&2
    nix flake update --flake $dir $argv; or return
    pushd $dir
    scripts/fhs-smoke
    set -l rc $status
    popd
    return $rc
end
