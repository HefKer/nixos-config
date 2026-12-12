function stream --description 'Start or stop Sunshine on the desktop (stream off also brings its left monitor back)'
    set -l action
    switch "$argv[1]"
        case on
            set action start
        case off
            set action stop
        case '*'
            echo "usage: stream on|off" >&2
            return 2
    end

    if test (hostname) = desktop
        systemctl --user $action sunshine
    else
        ssh desktop systemctl --user $action sunshine
    end
end
