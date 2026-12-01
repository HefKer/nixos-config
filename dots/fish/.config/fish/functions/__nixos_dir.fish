# Directory of a ~/nixos checkout: `main` is ~/nixos itself, any other name a
# linked worktree. With no name, the worktree $PWD is in, else main.
# Fails, naming the valid ones, on a name that is neither.
function __nixos_dir
    set -l root ~/nixos
    set -l trees $root/.claude/worktrees
    set -l names (__nixos_worktrees)
    set -l name $argv[1]
    if test -z "$name"
        set name (string replace -rf '^'(string escape --style=regex -- $trees)'/([^/]+)(/.*)?$' '$1' -- $PWD)
        contains -- "$name" $names; or set name main
    end
    if test $name = main
        echo $root
    else if contains -- $name $names
        echo $trees/$name
    else
        echo "unknown worktree '$name'; valid: "(string join ', ' main $names) >&2
        return 1
    end
end
