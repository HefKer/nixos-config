function mkp --description "New project ~/dev/<name> from a template of the ~/nixos flake: flake init, git init, direnv allow, zoxide add, cd in"
    argparse h/help -- $argv; or return
    if set -q _flag_help; or test (count $argv) -ne 2
        echo "usage: mkp <template> <name>" >&2
        set -q _flag_help; and return 0; or return 2
    end
    set -l template $argv[1]
    set -l dir ~/dev/$argv[2]
    set -l templates (__mkp_templates); or return
    if not contains -- $template $templates
        echo "unknown template '$template'; valid: "(string join ', ' $templates) >&2
        return 1
    end
    if test -e $dir
        echo "$dir already exists" >&2
        return 1
    end
    mkdir -p $dir; or return
    if not begin
            builtin cd $dir
            and nix flake init -t ~/nixos#$template
            and git init
        end
        # Nothing was there before, so drop the half-made project.
        builtin cd -
        command rm -rf $dir
        return 1
    end
    git add -A # the flake can't see untracked files; no commit is forced
    direnv allow
    zoxide add $dir
end
