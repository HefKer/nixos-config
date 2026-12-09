function pas --description "Select a pac sign-in profile by name; with no name, pick one from the list"
    if set -q argv[1]
        command pac auth select --name $argv
        return
    end
    set -l row (command pac auth list | string match -r '^\[\d+\].*' | command fzf --height 40% --prompt 'pac profile> ')
    or return
    command pac auth select --index (string match -r '\d+' -- $row)[1]
end
