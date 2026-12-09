function __pac_profile_names --description "Names of pac's sign-in profiles, one per line"
    set -l file (set -q XDG_DATA_HOME; and echo $XDG_DATA_HOME; or echo ~/.local/share)/Microsoft/PowerAppsCli/authprofiles_v2.json
    # the file is read first: pac takes about a second to start
    set -l names (jq -r '(.Profiles // .profiles // [])[] | (.Name // .name // empty)' $file 2>/dev/null | string match -rv '^$')
    if not set -q names[1]
        # rows read "[1] * UNIVERSAL name user ..."; a profile without a name has its user there
        set names (command pac auth list 2>/dev/null | string replace -rf '^\[\d+\]\s+(?:\*\s+)?\S+\s+(\S+).*' '$1' | string match -v '*@*')
    end
    string join \n -- $names
end
