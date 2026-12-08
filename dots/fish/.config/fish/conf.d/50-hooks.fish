# Event handlers. These must be defined eagerly — fish does not autoload a
# function just because its event fires, so they cannot live in functions/.

status is-interactive || exit 0

function __auto_ls --on-variable PWD
    ls
end

# The blank line between a command's output and the next prompt. Starship's
# add_newline would put it at the top of every prompt, pushing the first one
# down a line, and the transient prompt would draw over it. Skipped after
# `clear` so the prompt lands on the top line there too.
function __prompt_gap --on-event fish_postexec
    string match -qr '^\s*clear\s*$' -- $argv[1]; or echo
end

# A command that ran this long and ended while its pane was out of view
# becomes an attention item (pkgs/attention). Short ones make no call at all;
# an interrupted one (130, Ctrl-C) and the interactive ones listed here none.
if command -q attention
    set -g __attention_min_ms 30000
    set -g __attention_skip nvim vim vi nano hx emacs less more man ssh mosh \
        claude claude-hulio clanker lazygit tig htop btop top y yazi fzf \
        bluetui impala wiremix kalker herdr fish bash zsh sh nix-shell \
        'nix develop' 'nix shell' fg
    function __attention_long_command --on-event fish_postexec
        set -l code $status
        test $CMD_DURATION -ge $__attention_min_ms; or return
        test $code -eq 130; and return
        set -l words (string split -n ' ' -- (string trim -- $argv[1]))
        contains -- "$words[1]" sudo doas command builtin exec env time; and set -e words[1]
        contains -- "$words[1]" $__attention_skip; or contains -- "$words[1] $words[2]" $__attention_skip; and return
        command attention command $code $CMD_DURATION $fish_pid $argv[1] &>/dev/null &
        disown $last_pid 2>/dev/null
    end
end
