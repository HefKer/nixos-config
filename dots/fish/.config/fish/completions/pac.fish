# Only the sign-in profile names: pac ships no completions of its own.
complete -c pac -n '__fish_seen_subcommand_from auth; and __fish_seen_subcommand_from select delete name update' \
    -s n -l name -x -a '(__pac_profile_names)'
