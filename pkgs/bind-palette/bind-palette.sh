# One fuzzy search over every scope's binds: niri and DMS, the desktop leader,
# qutebrowser, nvim, fish and kanata. Each row shows the trigger beside its action, so
# searching teaches the bind. Window-manager, shell and leader rows run; app rows
# copy their trigger. Rows the ignore file names are hidden: Alt+H hides the selected
# row, Alt+Shift+H switches to the hidden rows, where Alt+H un-hides one.
#   bind-palette                 pick in fzf, in a floating WezTerm
#   bind-palette list            print the shown rows as TSV: scope, trigger, action, command
#   bind-palette list --all      every row, ignoring the ignore file
#   bind-palette list --hidden   the hidden rows, each with what hides it as a fifth field

# Every reader's rows go through this: tabs and newlines inside a field become spaces, and no escaping, which @tsv adds and the shell would keep.
tsv='map(. // "" | tostring | gsub("[\t\n]"; " ")) | join("\t")'
leader_config="${XDG_CONFIG_HOME:-$HOME/.config}/wlr-which-key/config.yaml"
# dots: bind-palette/. Blank lines and # comments aside, each line is a scope and a trigger
# joined by a tab, hiding that row, or ~ and an extended regex matched against the row's
# scope, trigger and action joined by tabs.
ignore_file="${XDG_CONFIG_HOME:-$HOME/.config}/bind-palette/ignore"

# niri prints spawn arguments shell-quoted, and spawn-sh's script as one quoted string.
niri_rows() {
  dms keybinds show niri | jq -r '
    .binds[][]
    | (.action | if startswith("spawn-sh ") then .[9:] | ltrimstr("\"") | rtrimstr("\"") | gsub("\\\\+\""; "\"")
                 elif startswith("spawn ") then .[6:]
                 else "niri msg action " + . end) as $cmd
    | [ (if (.action | test("\\bdms ")) then "shell" else "wm" end),
        .key,
        (if (.desc // "") == "" then .action else .desc end),
        $cmd ]
    | '"$tsv"
}

# Every leaf of the leader's menu, its keys joined after the trigger niri binds to wlr-which-key.
leader_rows() {
  [[ -r $leader_config ]] || return 0
  local trigger
  trigger=$(dms keybinds show niri | jq -r '[.binds[][] | select(.action | test("^spawn wlr-which-key"))][0].key // "Mod+Ctrl+Space"')
  yq -o=json '.menu' "$leader_config" | jq -r --arg t "$trigger" '
    def walk_menu($keys; $path):
      .[] | (.key | if type == "array" then .[0] else . end) as $k | .desc as $d
      | if .submenu then .submenu | walk_menu($keys + [$k]; $path + [$d | ltrimstr("+")])
        else ["leader", ([$t] + $keys + [$k] | join(" ")), (($path + [$d]) | join(" › ")), .cmd] end;
    walk_menu([]; []) | '"$tsv"
}

# qutebrowser's effective binds, which its config.py writes on every load (dots: bindsdump.py); asking the running browser over IPC would raise its window.
qutebrowser_rows() {
  local binds="${XDG_CACHE_HOME:-$HOME/.cache}/qutebrowser/binds.json"
  [[ -r $binds ]] || return 0
  jq -r 'to_entries[] | .key as $m | .value | to_entries[]
    | ["qutebrowser", (if $m == "normal" then .key else "\($m): \(.key)" end), .value, ""] | '"$tsv" "$binds"
}

# nvim's global maps with a description; buffer-local ones stay on <leader>sk.
nvim_rows() {
  nvim --headless -i NONE +'lua
    local rows = {}
    for _, m in ipairs({ "n", "x", "i", "o", "t", "c" }) do
      for _, k in ipairs(vim.api.nvim_get_keymap(m)) do
        if k.desc and k.desc ~= "" then
          local lhs = vim.fn.keytrans(k.lhs)
          rows[#rows + 1] = table.concat({ "nvim", m == "n" and lhs or (m .. ": " .. lhs), k.desc:gsub("[\t\n]", " "), "" }, "\t")
        end
      end
    end
    io.stdout:write(table.concat(rows, "\n") .. "\n")' +qa 2>/dev/null
}

# The fish scope: a hand-picked list (dots: fish/binds.tsv), not every preset. A row whose key fish no longer binds in vi insert mode is dropped; a trigger with a space describes a gesture (Tab after `cmd -`) and always stays.
fish_rows() {
  local list="${XDG_CONFIG_HOME:-$HOME/.config}/fish/binds.tsv" live
  [[ -r $list ]] || return 0
  # Binds load at the first prompt, which never comes: run its setup by hand, which also prints terminal codes, so the binds come out on fd 3. The key follows `-M insert` in each `bind` line.
  live=$(fish -ic '__fish_config_interactive; bind -M insert >&3' 3>&1 </dev/null >/dev/null 2>&1 |
    awk '$1 == "bind" { for (i = 2; i < NF; i++) if ($i == "-M") { print $(i + 2); break } }')
  # Through the environment, since -v would read the keys' backslashes as escapes.
  live=$live awk -F'\t' '
    BEGIN { n = split(ENVIRON["live"], keys, "\n"); for (i = 1; i <= n; i++) bound[keys[i]] }
    /^#/ || NF < 2 { next }
    { key = tolower($1); gsub(/\+/, "-", key) }
    $1 ~ / / || key in bound { printf "fish\t%s\t%s\t\n", $1, $2 }' "$list"
}

# kanata's home-row mods and held layers: Fn1 is Caps held, Fn2 is Tab inside Fn1, Nav is Space held, Symbol is the Wooting's right space held. Aliases (@...) without a name below and keys mapped to themselves are skipped.
kanata_rows() {
  [[ -r $kanata_keymap ]] || return 0
  awk '
    BEGIN {
      split("bspc Backspace del Delete ret Enter esc Escape grv Grave ins Insert pgup PageUp pgdn PageDown " \
            "home Home end End lft Left left Left rght Right up Up down Down prnt PrintScreen caps CapsLock " \
            "pp Play/Pause prev PreviousTrack next NextTrack micmute MicMute mrgt MouseRight lrld ReloadKanata " \
            "menu Menu tab Tab spc Space ralt RightAlt rmet RightSuper rctl RightCtrl " \
            "lmet Super lalt Alt lctl Ctrl lsft Shift rsft Shift", pairs, " ")
      for (i = 1; i < length(pairs); i += 2) name[pairs[i]] = pairs[i + 1]
      # Macro aliases, named after what they do.
      name["@nva"] = "Open a line below (with f: above)"
      name["@nvx"] = "Delete the line (with f: to its end)"
      name["@nve"] = "Change the word (with f: to the line end)"
      name["@nvy"] = "Copy the line"
      name["@fnl"] = "Fn Lock"
      # Shifted keys in the Symbol layer, named by the character they type.
      name["S-grv"] = "~"; name["S-\\"] = "|"; name["S-["] = "{"; name["S-]"] = "}"
    }
    # No match() here: the home-row loop below relies on its RSTART.
    function key(k,   mods, m) {
      if (k in name) return name[k]
      # C-rght, C-S-z: modifier prefixes.
      while (length(k) > 2 && substr(k, 2, 1) == "-" && index("CSAM", m = substr(k, 1, 1))) {
        mods = mods (m == "C" ? "Ctrl+" : m == "S" ? "Shift+" : m == "A" ? "Alt+" : "Super+")
        k = substr(k, 3)
      }
      return mods ((k in name) ? name[k] : toupper(k))
    }
    # A home-row mod alias: hra (t! hrm a lmet $left-mods), several per line.
    /\(t! hrm / {
      line = $0
      while (match(line, /\(t! hrm [^ ]+ [^ ]+/)) {
        split(substr(line, RSTART + 8, RLENGTH - 8), hr, " ")
        printf "kanata\tHold %s\t%s\t\n", key(hr[1]), key(hr[2])
        line = substr(line, RSTART + RLENGTH)
      }
      next
    }
    /^\(deflayermap \(fn1\)/ { layer = "Fn1"; next }
    /^\(deflayermap \(fn2\)/ { layer = "Fn1+Tab"; next }
    /^\(deflayermap \(nav\)/ { layer = "Space"; next }
    /^\(deflayermap \(symbol\)/ { layer = "RightSpace"; next }
    # Any other top-level form ends the layer: a defalias after it is not its keys.
    /^\(/ { layer = ""; next }
    layer == "" || /^[[:space:]]*;/ { next }
    {
      sub(/\)[[:space:]]*$/, "")
      for (i = 1; i < NF; i += 2) {
        src = $i; dst = $(i + 1)
        # ___ maps every other key: XX in the Symbol layer, keys that do nothing.
        if ((dst ~ /^@/ && !(dst in name)) || src == dst || src == "___") continue
        printf "kanata\t%s+%s\t%s\t\n", layer, key(src), key(dst)
      }
    }' "$kanata_keymap"
}

all_rows() {
  # Each source fails alone, so one broken reader drops one scope, not the palette.
  niri_rows || true
  leader_rows || true
  qutebrowser_rows || true
  nvim_rows || true
  fish_rows || true
  kanata_rows || true
}

# The ignore file's lines that apply. A pattern that doesn't compile is reported on stderr and skipped, so it hides nothing rather than ending the filter.
ignore_lines() {
  [[ -r $ignore_file ]] || return 0
  local line
  while IFS= read -r line || [[ -n $line ]]; do
    line=${line%$'\r'}
    [[ -z $line || $line == '#'* ]] && continue
    # Through the environment, as the filter reads it, so the backslashes mean the same.
    if [[ $line == '~'* ]] && ! re=${line:1} gawk 'BEGIN { if ("" ~ ENVIRON["re"]) {} }' 2>/dev/null; then
      echo "bind-palette: invalid pattern skipped: $line" >&2
      continue
    fi
    printf '%s\n' "$line"
  done <"$ignore_file"
}

# Rows on stdin. shown prints those no line hides; hidden prints the others, with a fifth field: "row" for an exact-row line, or the ~pattern.
classify() {
  local rules
  rules=$(ignore_lines)
  rules=$rules gawk -F'\t' -v OFS='\t' -v view="$1" '
    BEGIN {
      n = split(ENVIRON["rules"], r, "\n")
      for (i = 1; i <= n; i++)
        if (substr(r[i], 1, 1) == "~") pat[++np] = substr(r[i], 2)
        else if (r[i] != "") exact[r[i]]
    }
    {
      by = ""
      if (($1 "\t" $2) in exact) by = "row"
      else for (i = 1; i <= np; i++) if (($1 "\t" $2 "\t" $3) ~ pat[i]) { by = "~" pat[i]; break }
    }
    view == "shown" && by == "" { print; next }
    view == "hidden" && by != "" { print $1, $2, $3, $4, by }'
}

list() {
  case "${1:-}" in
    "") all_rows | classify shown ;;
    --all) all_rows ;;
    --hidden) all_rows | classify hidden ;;
    *) usage ;;
  esac
}

hide() {
  mkdir -p "$(dirname "$ignore_file")"
  # A last line without its newline would swallow the new one.
  if [[ -s $ignore_file && -n $(tail -c1 "$ignore_file") ]]; then echo >>"$ignore_file"; fi
  # Appending, and the rewrite in unhide, write through the link into dots.
  printf '%s\t%s\n' "$1" "$2" >>"$ignore_file"
}

unhide() {
  local rest
  rest=$(line="$1"$'\t'"$2" gawk '{ l = $0; sub(/\r$/, "", l) } l != ENVIRON["line"]' "$ignore_file")
  if [[ -n $rest ]]; then printf '%s\n' "$rest" >"$ignore_file"; else : >"$ignore_file"; fi
}

# The palette runs in two processes. pick opens a floating WezTerm (niri's window-rule for
# app-id bind-palette) and waits for it to close; the terminal runs palette, which reads the
# rows once into $BIND_PALETTE_DIR and searches them in fzf. Alt+H and Alt+Shift+H call back
# into this script (key), which rewrites the ignore file and has fzf reload the list (rows),
# so the query and the cursor stay. Enter leaves the picked line in the dir for pick.
self=$(realpath "$0")

pick() {
  local dir line scope trigger action cmd
  dir=$(mktemp -d)
  # shellcheck disable=SC2064 # expand now: the local is gone by the time EXIT fires.
  trap "rm -rf '$dir'" EXIT
  # exit_behavior: Esc exits fzf non-zero, which would otherwise leave the window open.
  BIND_PALETTE_DIR=$dir wezterm --config 'exit_behavior="Close"' \
    start --always-new-process --class bind-palette -- "$BASH" "$self" palette || true
  [[ -s $dir/pick ]] || return 0
  line=$(<"$dir/pick")
  # The fields after the display column: scope, trigger, action, command.
  scope=$(cut -f1 <<<"$line")
  trigger=$(cut -f2 <<<"$line")
  action=$(cut -f3 <<<"$line")
  cmd=$(cut -f4 <<<"$line")
  # Run once the terminal is gone, so a window action lands on the window that was focused before it.
  if [[ -n $cmd ]]; then
    # Detached, as niri's own spawn runs it.
    setsid -f sh -c "$cmd" </dev/null >/dev/null 2>&1
  else
    printf '%s' "$trigger" | wl-copy
    notify-send -a "Bind palette" "$scope: $trigger" "$action (trigger copied)"
  fi
}

# fzf's lines for the current view: scope, trigger, action, command, what hides it (empty when
# shown), then the column fzf shows and searches.
rows() {
  classify "$(<"$BIND_PALETTE_DIR/view")" <"$BIND_PALETTE_DIR/all" |
    awk -F'\t' -v OFS='\t' '{ print $1, $2, $3, $4, $5, sprintf("%-12s %-28s %s%s", "[" $1 "]", $2, $3, ($5 ~ /^~/ ? "   ⟵ " $5 : "")) }'
}

# The fzf actions that show $1's view: its prompt and hint, then its rows.
show_view() {
  local reload
  printf '%s\n' "$1" >"$BIND_PALETTE_DIR/view"
  reload=$(printf '%q ' "$BASH" "$self" rows)
  if [[ $1 == shown ]]; then
    printf 'change-prompt(bind › )+change-header(Alt+H hide · Alt+Shift+H hidden)+reload:%s' "$reload"
  else
    printf 'change-prompt(hidden › )+change-header(Alt+H un-hide · Alt+Shift+H back)+reload:%s' "$reload"
  fi
}

# fzf's transform for Alt+H (key hide LINE) and Alt+Shift+H (key view): prints the actions to run, or nothing.
key() {
  local view line scope trigger by
  view=$(<"$BIND_PALETTE_DIR/view")
  if [[ ${1:-} == view ]]; then
    if [[ $view == hidden ]]; then
      show_view shown
    elif [[ -z $(classify hidden <"$BIND_PALETTE_DIR/all") ]]; then
      notify-send -a "Bind palette" "Nothing hidden" "Alt+H on a row hides it"
    else
      show_view hidden
    fi
    return 0
  fi
  line=${2:-}
  # No row under the cursor: the query matches nothing.
  [[ -n $line ]] || return 0
  # cut, not read: read collapses runs of tabs, which shifts an empty field.
  scope=$(cut -f1 <<<"$line")
  trigger=$(cut -f2 <<<"$line")
  if [[ $view == shown ]]; then
    hide "$scope" "$trigger"
    show_view shown
    return 0
  fi
  by=$(cut -f5 <<<"$line")
  if [[ $by != row ]]; then
    notify-send -a "Bind palette" "Hidden by a pattern" "$by"$'\n'"Edit $ignore_file to show it"
    return 0
  fi
  unhide "$scope" "$trigger"
  # The last one un-hidden leaves nothing to show here.
  if [[ -n $(classify hidden <"$BIND_PALETTE_DIR/all") ]]; then show_view hidden; else show_view shown; fi
}

# Inside the terminal pick opens. Always exits 0, so the window closes.
palette() {
  local errs key_cmd line
  errs=$(ignore_lines 2>&1 >/dev/null)
  [[ -z $errs ]] || notify-send -a "Bind palette" "Ignore file: pattern skipped" "$errs"
  # Read once: the readers are the slow part, and a hide only reclassifies.
  all_rows >"$BIND_PALETTE_DIR/all"
  echo shown >"$BIND_PALETTE_DIR/view"
  key_cmd=$(printf '%q ' "$BASH" "$self" key)
  line=$(rows | fzf --delimiter '\t' --with-nth 6 --layout reverse --info inline-right \
    --prompt 'bind › ' --header 'Alt+H hide · Alt+Shift+H hidden' \
    --bind "alt-h:transform:$key_cmd hide {}" --bind "alt-H:transform:$key_cmd view") || return 0
  printf '%s\n' "$line" >"$BIND_PALETTE_DIR/pick"
}

usage() {
  echo "usage: bind-palette [pick | list [--all | --hidden]]" >&2
  exit 2
}

case "${1:-pick}" in
  pick) pick ;;
  # pick's own: inside its terminal, and fzf's callbacks.
  palette) palette || true ;;
  rows) rows ;;
  key) key "${@:2}" ;;
  list) list "${2:-}" ;;
  *) usage ;;
esac
