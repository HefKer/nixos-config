function nfu --description "nix flake update in a ~/nixos checkout (the worktree \$PWD is in, else main), then scripts/fhs-smoke on the result"
    # Updates often break a bubblewrap app (nvidia, roughly monthly); fhs-smoke builds
    # the updated system without switching and starts every sandbox to show it first.
    set -l dir (__nixos_dir); or return
    echo (set_color --bold)"nix flake update $argv in $dir, then scripts/fhs-smoke"(set_color normal) >&2
    set -l log (set -q XDG_STATE_HOME; and echo $XDG_STATE_HOME; or echo ~/.local/state)/nixos-logs/flake-update.log
    mkdir -p (path dirname $log)
    pushd $dir
    # script(1) logs it with the progress bar intact.
    SHELL=(status fish-path) script -qefc "nix flake update --flake $(string escape -- $dir $argv | string join ' '); and scripts/fhs-smoke" $log
    set -l rc $status
    popd
    contains $rc 0 130; or ~/nixos/dots/scripts/build-failed "nfu (nix flake update, then scripts/fhs-smoke)" $log
    return $rc
end
