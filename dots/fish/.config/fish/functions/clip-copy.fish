# Copies stdin to the clipboard of the machine typing. Inside herdr or over SSH that is
# the attached terminal's, reached by OSC 52 (herdr forwards it); wl-copy would fill
# this host's instead.
function clip-copy
    if set -q HERDR_ENV; or set -q SSH_TTY
        base64 -w0 | read -l b64
        printf '\e]52;c;%s\a' $b64 >/dev/tty
    else
        # wl-copy stays running to serve the clipboard; disowned so fish doesn't wait on it.
        wl-copy 2>/dev/null &
        disown
    end
end
