# Files an idea as an issue in a project's GitHub tracker, queueing it locally when filing fails.

self=$(readlink -f "$0")
config=${BACKLOG_CONFIG:-${XDG_CONFIG_HOME:-$HOME/.config}/backlog/projects.yaml}
state=${XDG_STATE_HOME:-$HOME/.local/state}/backlog
queue=$state/queue.jsonl
images=$state/images
recent=$state/recent
visibility=$state/visibility
drafts=$state/drafts
# A queued line failing this many times for a reason other than the network raises one notification.
max_fails=3
# How long a repo's private/public answer is trusted before gh is asked again.
visibility_ttl=86400
notify=0

usage() {
  cat <<'EOF'
backlog add [--image FILE] [PROJECT] "TITLE // BODY"
                                        file an idea; " //" splits title from body (a URL's :// doesn't), and
                                        any lines after the first continue the body; stdin, if not a terminal,
                                        is appended to the body; --image embeds FILE, uploaded to the config's
                                        attachments_repo
backlog prompt [PROJECT]                fuzzel picks a project (or take PROJECT), then a floating nvim takes the
                                        idea: first line the title, the rest the body, pasted images embedded;
                                        :wq files it in the background, :q! keeps it as the project's draft,
                                        reopened next time; an emptied buffer discards it
backlog upload FILE                     upload FILE to the config's attachments_repo and print its embed URL
backlog fetch [--project NAME] N [DIR]  download every GitHub-hosted image embedded in issue N's body and
                                        comments into DIR (default .) and print their paths
backlog triage-list [--project NAME] [--label LABEL]...
                                        one line per open issue: number, labels, age, comment count,
                                        title and the start of the body
backlog flush [--notify]                re-send the offline queue
backlog queue                           list what is queued
backlog setup                           create the configured labels in every configured repo, and the
                                        attachments_repo (private) if missing
backlog projects                        list the configured projects, best guess first
fetch and triage-list read the tracker of --project, else of the project the working directory guesses
EOF
}

die() {
  echo "backlog: $*" >&2
  exit 1
}

# The config as JSON, with each project's defaults filled in.
projects_json() {
  [ -f "$config" ] || die "no config at $config"
  yq -o=json '.' "$config" | jq -c '[.projects[] | {
    name, repo,
    match: ([.name] + (.match // []) | map(ascii_downcase)),
    labels: (.labels // ["needs-triage", "capture"]),
    public_ok: (.public_ok // false)
  }]'
}

# The private repo images are uploaded to, or nothing.
attachments_repo() {
  [ -f "$config" ] || die "no config at $config"
  yq -r '.attachments_repo // ""' "$config"
}

project() {
  projects_json | jq -ce --arg n "$1" '.[] | select(.name == $n)' || die "no project '$1' (see: backlog projects)"
}

# The working directory's best-guess project, saying so on stderr when nothing matches it.
cwd_project() {
  local name
  name=$(ordered "$PWD" | head -n 1)
  [ -n "$name" ] || die "no projects in $config"
  [ -n "$(guess "$PWD")" ] || echo "backlog: nothing matches $PWD; using the most recent project, $name" >&2
  echo "$name"
}

# The repo of project $1, or of the working directory's guess when $1 is empty.
target_repo() {
  local name=$1 p
  [ -n "$name" ] || name=$(cwd_project) || exit 1
  p=$(project "$name") || exit 1
  jq -r .repo <<<"$p"
}

# Names of the projects whose match words appear in $1, in config order.
guess() {
  projects_json | jq -r --arg h "${1,,}" '.[] | select(any(.match[]; . as $w | $h | contains($w))) | .name'
}

# Every project name once: the guesses for $1, then the most recently used, then the rest.
ordered() {
  {
    guess "$1"
    [ -f "$recent" ] && cat "$recent"
    projects_json | jq -r '.[].name'
  } | awk 'NF && !seen[$0]++' | grep -Fxf <(projects_json | jq -r '.[].name')
}

remember() {
  mkdir -p "$state"
  { echo "$1"; [ -f "$recent" ] && grep -Fxv -- "$1" "$recent"; } | head -n 20 >"$recent.tmp" || true
  mv -f "$recent.tmp" "$recent"
}

# A project's draft file; % and / are escaped so any name is one file.
draft_file() {
  local n=${1//%/%25}
  echo "$drafts/${n//\//%2F}"
}

# A blank $2 clears project $1's draft rather than saving it.
save_draft() {
  local f
  if [ -z "$(trim "$2")" ]; then
    clear_draft "$1"
    return 0
  fi
  f=$(draft_file "$1")
  mkdir -p "$drafts"
  printf '%s' "$2" >"$f.tmp"
  mv -f "$f.tmp" "$f"
}

clear_draft() {
  rm -f "$(draft_file "$1")"
}

has_draft() {
  [ -s "$(draft_file "$1")" ]
}

read_draft() {
  printf '%s' "$(<"$(draft_file "$1")")"
}

focused_window() {
  niri msg -j focused-window 2>/dev/null | jq -r '"\(.title // "") \(.app_id // "")"' 2>/dev/null || true
}

# Splits $1 into title and body: its first non-blank line split as split_line does, the lines after it continuing the body.
split_text() {
  local s=$1 rest=""
  while [[ $s == *$'\n'* && -z $(trim "${s%%$'\n'*}") ]]; do s=${s#*$'\n'}; done
  [[ $s != *$'\n'* ]] || rest=${s#*$'\n'}
  split_line "${s%%$'\n'*}"
  while [[ $rest == *$'\n'* && -z $(trim "${rest%%$'\n'*}") ]]; do rest=${rest#*$'\n'}; done
  [ -n "$(trim "$rest")" ] || rest=""
  rest=${rest%"${rest##*[![:space:]]}"}
  if [ -n "$rest" ]; then body=${body:+$body$'\n'}$rest; fi
}

# Splits $1 at the first " //" followed by a space or the end, so a URL's "://" stays in the title.
split_line() {
  local s=$1 pre=""
  title=$1 body=""
  while [[ $s == *" //"* ]]; do
    pre+=${s%%" //"*}
    s=${s#*" //"}
    if [[ -z $s || $s == [[:space:]]* ]]; then
      title=$pre body=$s
      break
    fi
    pre+=" //"
  done
  title=$(trim "$title")
  body=$(trim "$body")
}

trim() {
  local s=$1
  s=${s#"${s%%[![:space:]]*}"}
  printf '%s\n' "${s%"${s##*[![:space:]]}"}"
}

# gh's message for a failure that retrying with a network would fix.
is_network() {
  grep -qiE 'error connecting|dial tcp|connection refused|no such host|i/o timeout|TLS handshake|network is unreachable|temporary failure in name resolution|context deadline exceeded|could not resolve host' <<<"$1"
}

note() {
  [ "$notify" = 1 ] || return 0
  notify-send -a backlog "$@" || true
}

# Low urgency, with an action that opens the issue; waits for the action, so callers background it.
note_filed() {
  local repo=$1 url=$2
  echo "$url"
  [ "$notify" = 1 ] || return 0
  [ "$(notify-send -a backlog -u low -A open="Open" "$repo#${url##*/} filed" 2>/dev/null)" = open ] &&
    qutebrowser "$url" >/dev/null 2>&1
  return 0
}

# Prints true or false for whether $1 is private, from the cache when fresh; fails with gh's error.
is_private() {
  local repo=$1 now line answer at
  now=$(date +%s)
  mkdir -p "$state"
  if [ -f "$visibility" ] && line=$(awk -F'\t' -v r="$repo" '$1 == r' "$visibility" | tail -n 1) && [ -n "$line" ]; then
    IFS=$'\t' read -r _ answer at <<<"$line"
    if ((now - at < visibility_ttl)); then
      echo "$answer"
      return 0
    fi
  fi
  if ! answer=$(gh api "repos/$repo" --jq .private 2>"$state/gh.err"); then
    cat "$state/gh.err"
    return 1
  fi
  { [ -f "$visibility" ] && awk -F'\t' -v r="$repo" '$1 != r' "$visibility"; printf '%s\t%s\t%s\n' "$repo" "$answer" "$now"; } >"$visibility.tmp" || true
  mv -f "$visibility.tmp" "$visibility"
  echo "$answer"
}

# The extension an image is stored under, from its name.
ext_of() {
  local base=${1##*/} ext=png
  [[ $base == *.* ]] && ext=${base##*.}
  echo "${ext,,}"
}

# Commits $1 to the attachments repo at its content hash, so a retry reuses it; prints the embed URL or the failure.
upload() {
  local file=$1 repo private path out url
  repo=$(attachments_repo)
  if [ -z "$repo" ]; then
    echo "no attachments_repo in $config"
    return 1
  fi
  if [ ! -f "$file" ]; then
    echo "the image $file is gone"
    return 1
  fi
  private=$(is_private "$repo") || {
    echo "$private"
    return 1
  }
  if [ "$private" != true ]; then
    echo "$repo is public; attachments_repo must be private"
    return 1
  fi
  path=$(date -u +%Y-%m-%d)/$(sha256sum "$file" | cut -c1-16).$(ext_of "$file")
  if out=$(base64 -w0 "$file" | jq -Rsc --arg m "backlog: $path" '{message: $m, content: .}' |
    gh api "repos/$repo/contents/$path" -X PUT --input - --jq .content.html_url 2>&1); then
    echo "$out?raw=true"
    return 0
  fi
  if url=$(gh api "repos/$repo/contents/$path" --jq .html_url 2>/dev/null); then
    echo "$url?raw=true"
    return 0
  fi
  echo "$out"
  return 1
}

# The images pasted into a capture that the text on stdin embeds, each once: files under $images, uploaded when filed.
local_images() {
  local u
  while IFS= read -r u; do
    if [[ $u == "$images/"* ]]; then echo "$u"; fi
  done < <(image_urls)
}

# Removes pasted image $1, and its capture's directory once empty.
remove_image() {
  rm -f "$1"
  [ "${1%/*}" = "$images" ] || rmdir "${1%/*}" 2>/dev/null || true
}

# Removes the pasted images the text on stdin embeds.
drop_images() {
  local f
  while IFS= read -r f; do remove_image "$f"; done < <(local_images)
}

# Files one issue, image $6 embedded. Exit 0 filed (URL on stdout), 2 refused as public, 3 network, 4 other (message).
send() {
  local repo=$1 title=$2 body=$3 labels=$4 public_ok=$5 image=${6:-} private out url
  if ! private=$(is_private "$repo"); then
    echo "$private"
    is_network "$private" && return 3
    return 4
  fi
  if [ "$private" != true ] && [ "$public_ok" != true ]; then
    echo "$repo is public; set public_ok: true in $config to allow it"
    return 2
  fi
  if [ -n "$image" ]; then
    if ! url=$(upload "$image"); then
      echo "$url"
      is_network "$url" && return 3
      return 4
    fi
    body=${body:+$body$'\n\n'}"![image]($url)"
  fi
  local pasted=$body f
  while IFS= read -r f; do
    if ! url=$(upload "$f"); then
      echo "$url"
      is_network "$url" && return 3
      return 4
    fi
    body=${body//"]($f)"/"]($url)"}
  done < <(local_images <<<"$pasted")
  local -a args=(issue create --repo "$repo" --title "$title" --body "$body")
  while read -r l; do args+=(--label "$l"); done < <(jq -r '.[]' <<<"$labels")
  if out=$(gh "${args[@]}" 2>&1); then
    drop_images <<<"$pasted"
    tail -n 1 <<<"$out"
    return 0
  fi
  echo "$out"
  is_network "$out" && return 3
  return 4
}

# Queues one idea; image $7, if given, is copied into the state dir, since the original may not outlive the queue.
enqueue() {
  local copy=""
  mkdir -p "$state"
  if [ -n "${7:-}" ]; then
    mkdir -p "$images"
    copy=$(mktemp --suffix=".$(ext_of "$7")" "$images/XXXXXXXX")
    cp -f "$7" "$copy"
  fi
  jq -nc --arg repo "$1" --arg title "$2" --arg body "$3" --argjson labels "$4" --argjson public_ok "$5" --argjson fails "$6" \
    --arg image "$copy" \
    '{repo: $repo, title: $title, body: $body, labels: $labels, public_ok: $public_ok, at: (now | todate), fails: $fails}
      + (if $image == "" then {} else {image: $image} end)' >>"$queue"
}

lock() {
  mkdir -p "$state"
  exec 9>"$state/lock"
  flock -w 120 9 || die "another backlog run holds $state/lock"
}

flush_locked() {
  local line repo title body labels public_ok image fails out rc offline=0 pending=()
  [ -s "$queue" ] || return 0
  while IFS= read -r -u 3 line; do
    [ -n "$line" ] || continue
    if [ "$offline" = 1 ]; then
      pending+=("$line")
      continue
    fi
    repo=$(jq -r .repo <<<"$line")
    title=$(jq -r .title <<<"$line")
    body=$(jq -r .body <<<"$line")
    labels=$(jq -c .labels <<<"$line")
    public_ok=$(jq -r '.public_ok // false' <<<"$line")
    image=$(jq -r '.image // ""' <<<"$line")
    rc=0
    out=$(send "$repo" "$title" "$body" "$labels" "$public_ok" "$image") || rc=$?
    case $rc in
      0)
        [ -z "$image" ] || rm -f "$image"
        note_filed "$repo" "$out" 9>&- &
        ;;
      2)
        [ -z "$image" ] || rm -f "$image"
        drop_images <<<"$body"
        echo "backlog: dropped '$title': $out" >&2
        note -u critical "backlog: dropped from queue" "$title — $out"
        ;;
      3)
        offline=1
        pending+=("$line")
        ;;
      *)
        fails=$(($(jq -r '.fails // 0' <<<"$line") + 1))
        echo "backlog: '$title' failed ($fails): $out" >&2
        line=$(jq -c --argjson f "$fails" '.fails = $f' <<<"$line")
        # Raised by the first notifying run at or past the limit, so a quiet CLI flush can't use it up.
        if ((fails >= max_fails)) && [ "$notify" = 1 ] && [ "$(jq -r '.notified // false' <<<"$line")" != true ]; then
          note -u critical "backlog: '$title' failed $fails times" "$repo: $out"
          line=$(jq -c '.notified = true' <<<"$line")
        fi
        pending+=("$line")
        ;;
    esac
  done 3<"$queue"
  if [ ${#pending[@]} -gt 0 ]; then printf '%s\n' "${pending[@]}"; fi >"$queue.tmp"
  mv -f "$queue.tmp" "$queue"
  [ -s "$queue" ] || rm -f "$queue"
}

cmd_flush() {
  [ "${1:-}" = --notify ] && notify=1
  [ -s "$queue" ] || return 0
  lock
  flush_locked
}

cmd_add() {
  local p name repo labels public_ok out rc=0 extra="" image="" from_capture=0
  while :; do
    case ${1:-} in
      -h | --help) usage && exit 0 ;;
      --notify) notify=1 && shift ;;
      --from-capture) from_capture=1 && shift ;;
      --image)
        [ $# -ge 2 ] || die "usage: backlog add [--image FILE] [PROJECT] \"TITLE // BODY\""
        image=$2 && shift 2
        ;;
      *) break ;;
    esac
  done
  # The prompt cleared its draft on filing, so text exiting unfiled and unqueued goes back, unless a newer draft was written meanwhile.
  if [ "$from_capture" = 1 ] && [ $# = 2 ]; then
    capture_name=$1 capture_text=$2
    # A newer draft wins, so this text's pasted images go.
    trap 'if has_draft "$capture_name"; then drop_images <<<"$capture_text"; else save_draft "$capture_name" "$capture_text"; fi' EXIT
  fi
  if [ -n "$image" ]; then
    [ -f "$image" ] && [ -r "$image" ] || die "no readable image at $image"
    [ -n "$(attachments_repo)" ] || die "--image needs attachments_repo: OWNER/NAME in $config"
  fi
  case $# in
    1) name=$(cwd_project) || exit 1 ;;
    2) name=$1 && shift ;;
    *) die "usage: backlog add [--image FILE] [PROJECT] \"TITLE // BODY\"" ;;
  esac
  [ -n "$name" ] || die "no projects in $config"
  p=$(project "$name")
  split_text "$1"
  [ -t 0 ] || extra=$(cat)
  if [ -n "$extra" ]; then body=${body:+$body$'\n\n'}$extra; fi
  [ -n "$title" ] || die "empty title"
  if [ -n "$(local_images <<<"$body")" ] && [ -z "$(attachments_repo)" ]; then
    note -u critical "backlog: not filed" "pasted images need attachments_repo: OWNER/NAME in $config"
    die "pasted images need attachments_repo: OWNER/NAME in $config"
  fi
  repo=$(jq -r .repo <<<"$p")
  labels=$(jq -c .labels <<<"$p")
  public_ok=$(jq -r .public_ok <<<"$p")
  lock
  remember "$name"
  flush_locked
  out=$(send "$repo" "$title" "$body" "$labels" "$public_ok" "$image") || rc=$?
  case $rc in
    3) enqueue "$repo" "$title" "$body" "$labels" "$public_ok" 0 "$image" ;;
    4) enqueue "$repo" "$title" "$body" "$labels" "$public_ok" 1 "$image" ;;
  esac
  case $rc in 0 | 3 | 4) trap - EXIT ;; esac
  # Released before any notification waits on its action, so the next capture needn't wait for it.
  exec 9>&-
  case $rc in
    0) note_filed "$repo" "$out" ;;
    2)
      note -u critical "backlog: refused" "$out"
      die "refused: $out"
      ;;
    3)
      note -u normal "backlog: queued (offline)" "$title"
      echo "backlog: queued (offline): $title" >&2
      ;;
    *)
      note -u critical "backlog: queued after an error" "$repo: $out"
      echo "backlog: queued after an error: $out" >&2
      wait
      exit 1
      ;;
  esac
  wait
}

# Opens capture dir $1's text for project $2 in a floating nvim and waits; config.backlog's env contract, passed by env so WezTerm can't drop it.
open_capture() {
  wezterm start --always-new-process --class backlog-capture -- \
    env BACKLOG_RESULT="$1/result" BACKLOG_DRAFT="$1/draft" BACKLOG_IMAGES="$3" BACKLOG_PROJECT="$2" \
    nvim -c "lua require('config.backlog').start()" "$1/text.md"
}

# Removes the images that the old text $1 embedded or that were pasted into $3, unless the new text $2 embeds them.
forget_images() {
  local f
  while IFS= read -r f; do
    [ -n "$f" ] || continue
    grep -qF -- "]($f)" <<<"$2" && continue
    remove_image "$f"
  done < <({ local_images <<<"$1"; find "$3" -type f; } | sort -u)
  rmdir "$3" 2>/dev/null || true
}

cmd_prompt() {
  local name idx n cap pasted old="" text result
  local -a names=() shown=() rest=()
  if [ $# -gt 0 ]; then
    name=$1
    if ! projects_json | jq -e --arg n "$name" 'any(.[]; .name == $n)' >/dev/null; then
      notify-send -a backlog "backlog: no project $name" "it is no longer in $config" || true
      exit 0
    fi
  else
    # Projects with a draft first, marked; --index maps the pick back to the bare name.
    while IFS= read -r n; do
      if has_draft "$n"; then
        names+=("$n") shown+=("$n ✎")
      else
        rest+=("$n")
      fi
    done < <(ordered "$(focused_window)")
    names+=("${rest[@]}") shown+=("${rest[@]}")
    [ ${#names[@]} -gt 0 ] || die "no projects in $config"
    idx=$(printf '%s\n' "${shown[@]}" |
      fuzzel --dmenu --only-match --index --prompt "backlog> " --lines "${#names[@]}" --width 40) || exit 0
    [ -n "$idx" ] || exit 0
    name=${names[$idx]}
  fi
  mkdir -p "$state/captures" "$images"
  cap=$(mktemp -d "$state/captures/XXXXXXXX")
  pasted=$(mktemp -d "$images/XXXXXXXX")
  if has_draft "$name"; then old=$(read_draft "$name"); fi
  printf '%s' "$old" >"$cap/text.md"
  open_capture "$cap" "$name" "$pasted" || true
  result=$(cat "$cap/result" 2>/dev/null || true)
  # Filed, the written file; else the buffer as nvim last copied it; else, if nvim never ran or changed nothing, the old draft.
  if [ "$result" = file ]; then
    text=$(<"$cap/text.md")
  elif [ -f "$cap/draft" ]; then
    text=$(<"$cap/draft")
  else
    text=$old
  fi
  rm -rf "$cap"
  forget_images "$old" "$text" "$pasted"
  if [ -z "$(trim "$text")" ]; then
    clear_draft "$name"
    exit 0
  fi
  if [ "$result" != file ]; then
    save_draft "$name" "$text"
    exit 0
  fi
  # Filed or queued, the text needs no draft; add restores it if the repo refuses it.
  clear_draft "$name"
  setsid -f "$self" add --notify --from-capture "$name" "$text" </dev/null >/dev/null 2>&1
  repeat record backlog prompt "$name"
}

cmd_queue() {
  [ -s "$queue" ] || {
    echo "queue empty"
    return 0
  }
  jq -r '"\(.at)  \(.repo)  \(.title)\(if (.fails // 0) > 0 then "  (failed \(.fails)x)" else "" end)"' "$queue"
}

# Labels gh doesn't know get these; any other label gets a plain grey.
label_spec() {
  case $1 in
    needs-triage) echo "FBCA04|Maintainer needs to evaluate this issue" ;;
    capture) echo "C2E0C6|Raw idea from backlog quick capture, not yet reviewed" ;;
    *) echo "EDEDED|" ;;
  esac
}

cmd_setup() {
  local repo labels label have spec out
  while IFS=$'\t' read -r repo labels; do
    have=$(gh label list --repo "$repo" --limit 500 --json name --jq '.[].name') || die "can't list labels in $repo"
    while read -r label; do
      if grep -Fxq -- "$label" <<<"$have"; then
        echo "$repo: $label exists"
        continue
      fi
      spec=$(label_spec "$label")
      gh label create "$label" --repo "$repo" --color "${spec%%|*}" --description "${spec#*|}" >/dev/null
      echo "$repo: $label created"
    done < <(jq -r '.[]' <<<"$labels")
  done < <(projects_json | jq -r 'group_by(.repo)[] | [.[0].repo, (map(.labels[]) | unique | tojson)] | @tsv')
  repo=$(attachments_repo)
  if [ -n "$repo" ]; then
    if out=$(gh api "repos/$repo" --jq .private 2>&1); then
      [ "$out" = true ] || die "$repo is public; attachments_repo must be private"
      echo "$repo: exists"
    elif [[ $out == *"Not Found"* ]]; then
      gh repo create "$repo" --private --description "Images embedded in backlog issues" >/dev/null
      echo "$repo: created (private)"
    else
      die "can't check $repo: $out"
    fi
  fi
}

# Uploads one image for an embed written elsewhere, such as an issue comment from nvim.
cmd_upload() {
  local out
  [ $# = 1 ] || die "usage: backlog upload FILE"
  [ -f "$1" ] && [ -r "$1" ] || die "no readable image at $1"
  out=$(upload "$1") || die "$out"
  echo "$out"
}

# Each image URL embedded in stdin, as markdown ![…](URL) or <img src="URL">, once each.
image_urls() {
  grep -oE '!\[[^]]*\]\([^) ]+|<img[^>]*[[:space:]]src="[^"]+' | sed -E 's/^!\[[^]]*\]\(//; s/^<img.*src="//' |
    awk '!seen[$0]++' || true
}

# The `gh api` contents path of a GitHub file URL (github.com/O/R/blob|raw/REF/PATH or
# raw.githubusercontent.com/O/R/REF/PATH); fails for any other URL.
api_path() {
  local u=${1%%[?#]*}
  if [[ $u =~ ^https?://github\.com/([^/]+)/([^/]+)/(blob|raw)/([^/]+)/(.+)$ ]]; then
    echo "repos/${BASH_REMATCH[1]}/${BASH_REMATCH[2]}/contents/${BASH_REMATCH[5]}?ref=${BASH_REMATCH[4]}"
  elif [[ $u =~ ^https?://raw\.githubusercontent\.com/([^/]+)/([^/]+)/([^/]+)/(.+)$ ]]; then
    echo "repos/${BASH_REMATCH[1]}/${BASH_REMATCH[2]}/contents/${BASH_REMATCH[4]}?ref=${BASH_REMATCH[3]}"
  else
    return 1
  fi
}

# Downloads an issue's images with gh's auth, so private attachments_repo ones come too.
cmd_fetch() {
  local name="" n dir repo text url api file err rc=0
  local -a urls=()
  local usage="usage: backlog fetch [--project NAME] N [DIR]"
  if [ "${1:-}" = --project ]; then
    [ $# -ge 2 ] || die "$usage"
    name=$2 && shift 2
  fi
  [ $# -ge 1 ] && [ $# -le 2 ] && [[ $1 =~ ^[0-9]+$ ]] || die "$usage"
  n=$1 dir=${2:-.}
  repo=$(target_repo "$name") || exit 1
  text=$(gh issue view "$n" --repo "$repo" --json body,comments --jq '.body, .comments[].body' 2>&1) ||
    die "can't read $repo#$n: $text"
  mapfile -t urls < <(image_urls <<<"$text")
  if [ ${#urls[@]} = 0 ]; then
    echo "backlog: $repo#$n embeds no images" >&2
    return 0
  fi
  mkdir -p "$dir"
  for url in "${urls[@]}"; do
    if ! api=$(api_path "$url"); then
      echo "backlog: skipped $url: not a GitHub file" >&2
      continue
    fi
    file=${api%%\?*}
    file=$dir/${file##*/}
    if err=$(gh api "$api" -H 'Accept: application/vnd.github.raw' 2>&1 >"$file.part") && [ -s "$file.part" ]; then
      mv -f "$file.part" "$file"
      echo "$file"
    else
      rm -f "$file.part"
      echo "backlog: can't fetch $url: $err" >&2
      rc=1
    fi
  done
  return "$rc"
}

# One line per open issue, clipped under 200 characters.
cmd_triage_list() {
  local name="" repo
  local -a filters=()
  local usage="usage: backlog triage-list [--project NAME] [--label LABEL]..."
  while [ $# -gt 0 ]; do
    case $1 in
      --label | --project)
        [ $# -ge 2 ] || die "$usage"
        if [ "$1" = --label ]; then filters+=(--label "$2"); else name=$2; fi
        shift 2
        ;;
      *) die "$usage" ;;
    esac
  done
  repo=$(target_repo "$name") || exit 1
  gh issue list --repo "$repo" --state open --limit 1000 "${filters[@]}" \
    --json number,title,body,labels,comments,createdAt |
    jq -r 'def clip($n): if length > $n then .[:$n - 1] + "…" else . end;
      .[] | (.body // "" | split("\n") | map(select(test("^\\s*(>|#|$)") | not)) | join(" ")
        | gsub("\\*\\*|`"; "") | gsub("\\s+"; " ") | ltrimstr(" ") | clip(150)) as $b
      | "#\(.number) [\([.labels[].name] | join(","))] \((now - (.createdAt | fromdateiso8601)) / 86400 | floor)d"
        + " \(.comments | length)c \(.title)\(if $b == "" then "" else " — " + $b end)"
      | clip(199)'
}

case ${1:-} in
  add) shift && cmd_add "$@" ;;
  upload) shift && cmd_upload "$@" ;;
  fetch) shift && cmd_fetch "$@" ;;
  triage-list) shift && cmd_triage_list "$@" ;;
  prompt) shift && cmd_prompt "$@" ;;
  flush) shift && cmd_flush "$@" ;;
  queue) cmd_queue ;;
  setup) cmd_setup ;;
  projects) ordered "$PWD" ;;
  -h | --help | help) usage ;;
  *) usage >&2 && exit 1 ;;
esac
