function nfu --description "nix flake update in a ~/nixos checkout (the worktree \$PWD is in, else main), then scripts/fhs-smoke on the result"
    # Updates often break a bubblewrap app (nvidia, roughly monthly); fhs-smoke builds
    # the updated system without switching and starts every sandbox to show it first.
    set -l dir (__nixos_dir); or return
    echo (set_color --bold)"nix flake update $argv in $dir, then scripts/fhs-smoke"(set_color normal) >&2
    nix flake update --flake $dir $argv; or return
    pushd $dir
    scripts/fhs-smoke
    set -l rc $status
    popd
    return $rc
end
