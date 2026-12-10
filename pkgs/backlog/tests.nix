{
  callPackage,
  jq,
  runCommandLocal,
  writeShellScriptBin,
}:
let
  # Fake GitHub: $FAKE/offline drops the network, $FAKE/broken fails a label, $FAKE/{public,missing}/<owner>_<repo>; a raw contents GET reads $FAKE/uploads.
  fakeGh = writeShellScriptBin "gh" ''
    net() { echo "error connecting to api.github.com" >&2; exit 1; }
    case "$1 $2" in
      "api repos/"*/contents/*)
        [ -e "$FAKE/offline" ] && net
        p=''${2#repos/}
        p=''${p%%\?*}
        f=$FAKE/uploads/''${p/\/contents\//\/}
        url="https://github.com/''${p%%/contents/*}/blob/main/''${p#*/contents/}"
        if [ "$3 $4" = "-X PUT" ]; then
          [ -e "$f" ] && { cat >/dev/null; echo "gh: sha wasn't supplied (HTTP 422)" >&2; exit 1; }
          mkdir -p "$(dirname "$f")"
          jq -r .content | base64 -d >"$f"
          echo "upload $p" >>"$LOG"
        else
          [ -e "$f" ] || { echo "gh: Not Found (HTTP 404)" >&2; exit 1; }
          [ "$3" = -H ] && { echo "fetch $2" >>"$LOG"; cat "$f"; exit 0; }
        fi
        echo "$url"
        ;;
      "api "*)
        [ -e "$FAKE/offline" ] && net
        r=''${2#repos/}
        [ -e "$FAKE/missing/''${r//\//_}" ] && { echo "gh: Not Found (HTTP 404)" >&2; exit 1; }
        if [ -e "$FAKE/public/''${r//\//_}" ]; then echo false; else echo true; fi
        echo "api $r" >>"$FAKE/api-calls"
        ;;
      "issue create")
        [ -e "$FAKE/offline" ] && net
        [ -e "$FAKE/broken" ] && { echo "could not add label: 'capture' not found" >&2; exit 1; }
        shift 2
        echo "create $*" >>"$LOG"
        n=$(($(cat "$FAKE/n" 2>/dev/null || echo 0) + 1))
        echo "$n" >"$FAKE/n"
        while [ "$1" != --repo ]; do shift; done
        echo "Creating issue in $2"
        echo "https://github.com/$2/issues/$n"
        ;;
      # An issue is $FAKE/issues/<n>.json, the list $FAKE/list.json; --jq is applied as gh would.
      "issue view")
        f=$FAKE/issues/$3.json
        [ -e "$f" ] || { echo "GraphQL: Could not resolve to an issue with the number of $3." >&2; exit 1; }
        while [ "$1" != --jq ]; do shift; done
        jq -r "$2" "$f"
        ;;
      "issue list")
        shift 2
        echo "list $*" >>"$LOG"
        cat "$FAKE/list.json"
        ;;
      "label list") cat "$FAKE/labels" 2>/dev/null || true ;;
      "label create") echo "label $3 $5" >>"$LOG" ;;
      "repo create") echo "repo create $3 $4" >>"$LOG" ;;
      *) echo "fake gh: unexpected $*" >&2; exit 1 ;;
    esac
  '';

  fakeNotify = writeShellScriptBin "notify-send" ''
    echo "notify $*" >>"$FAKE/notes"
  '';

  # The picker: answers with the next line of $FAKE/answers (RCLICK cancels), logging args, prompt and list.
  fakeFuzzel = writeShellScriptBin "fuzzel" ''
    echo "$*" >>"$FAKE/fuzzel-args"
    for a; do case $a in *"> ") echo "$a" >>"$FAKE/fuzzel-prompts" ;; esac; done
    cat >"$FAKE/fuzzel-list"
    n=$(($(cat "$FAKE/fuzzel-n" 2>/dev/null || echo 0) + 1))
    echo "$n" >"$FAKE/fuzzel-n"
    a=$(sed -n "''${n}p" "$FAKE/answers")
    [ "$a" = RCLICK ] && exit 2
    echo "$a"
  '';

  # The capture window: logs its args and runs the command after --, which ends in the fake nvim.
  fakeWezterm = writeShellScriptBin "wezterm" ''
    echo "$*" >>"$FAKE/wezterm-args"
    while [ "$1" != -- ]; do shift; done
    shift
    exec "$@"
  '';

  # The capture's nvim: $FAKE/edit's first line is how it leaves (file, draft, crash), the rest the text left; draft copies the buffer as config.backlog does; @IMG:F@ pastes $FAKE/F by path, @DROP:F@ pastes then deletes it.
  fakeNvim = writeShellScriptBin "nvim" ''
    f=''${!#}
    cp "$f" "$FAKE/seen"
    env | grep -E '^BACKLOG_(DRAFT|IMAGES|PROJECT|RESULT)=' | sed 's/=.*//' | sort | tr '\n' ' ' >"$FAKE/nvim-env"
    echo "$BACKLOG_PROJECT" >>"$FAKE/nvim-projects"
    result=$(head -n 1 "$FAKE/edit")
    text=$(tail -n +2 "$FAKE/edit")
    while [[ $text =~ @(IMG|DROP):([^@]+)@ ]]; do
      cp "$FAKE/''${BASH_REMATCH[2]}" "$BACKLOG_IMAGES/''${BASH_REMATCH[2]}"
      new=""
      [ "''${BASH_REMATCH[1]}" = IMG ] && new="![image]($BACKLOG_IMAGES/''${BASH_REMATCH[2]})"
      text=''${text//"''${BASH_REMATCH[0]}"/"$new"}
    done
    case $result in
      file) printf '%s\n' "$text" >"$f" && echo file >"$BACKLOG_RESULT" ;;
      draft) printf '%s\n' "$text" >"$BACKLOG_DRAFT" ;;
    esac
  '';

  backlog = callPackage ./. {
    gh = fakeGh;
    libnotify = fakeNotify;
    fuzzel = fakeFuzzel;
    wezterm = fakeWezterm;
  };
in
runCommandLocal "backlog-tests"
  {
    nativeBuildInputs = [
      backlog
      fakeNvim
      jq
    ];
  }
  ''
    export HOME=$PWD/home FAKE=$PWD/fake LOG=$PWD/log
    export BACKLOG_CONFIG=$PWD/projects.yaml
    mkdir -p "$HOME" "$FAKE/public"
    touch "$LOG"
    queue=$HOME/.local/state/backlog/queue.jsonl
    cat >"$BACKLOG_CONFIG" <<'EOF'
    projects:
      - name: nixos
        repo: o/nixos-issues
        match: [homelab]
      - name: dots
        repo: o/dots-issues
      - name: open
        repo: o/open
      - name: openok
        repo: o/openok
        public_ok: true
        labels: [idea]
    EOF
    touch "$FAKE/public/o_open" "$FAKE/public/o_openok"
    fail=0
    expect() {
      if [ "$1" != "$2" ]; then
        printf 'FAIL %s:\n  got      %s\n  expected %s\n' "$3" "$1" "$2"
        fail=1
      fi
    }

    expect "$(backlog add nixos 'img viewer // see https://x.y/z' </dev/null)" \
      "https://github.com/o/nixos-issues/issues/1" "add prints the issue URL"
    expect "$(tail -n 1 "$LOG")" \
      "create --repo o/nixos-issues --title img viewer --body see https://x.y/z --label needs-triage --label capture" \
      "text after // is the body, and both default labels are set"

    backlog add dots 'see https://a.b/c' </dev/null >/dev/null
    expect "$(tail -n 1 "$LOG")" \
      "create --repo o/dots-issues --title see https://a.b/c --body  --label needs-triage --label capture" \
      "a URL's :// stays in the title"

    echo "from stdin" | backlog add dots 'one // two' >/dev/null
    expect "$(tail -n 3 "$LOG")" \
      "create --repo o/dots-issues --title one --body two"$'\n\n'"from stdin --label needs-triage --label capture" \
      "stdin is appended to the body"

    backlog add dots "lines // first"$'\n'"  - second"$'\n\n'"third  "$'\n' </dev/null >/dev/null
    expect "$(tail -n 4 "$LOG")" \
      "create --repo o/dots-issues --title lines --body first"$'\n'"  - second"$'\n\n'"third --label needs-triage --label capture" \
      "lines after the first continue the body, keeping their Markdown"
    backlog add dots $'\n  \ntitled\n\n\nbody\n' </dev/null >/dev/null
    expect "$(tail -n 1 "$LOG")" "create --repo o/dots-issues --title titled --body body --label needs-triage --label capture" \
      "blank lines before the title and before the body are dropped"
    backlog add dots 'local // ![x](/tmp/elsewhere.png)' </dev/null >/dev/null
    expect "$(tail -n 1 "$LOG")" \
      "create --repo o/dots-issues --title local --body ![x](/tmp/elsewhere.png) --label needs-triage --label capture" \
      "an image path outside the capture's images is left as written"

    mkdir -p "$PWD/dev/homelab-thing"
    (cd "$PWD/dev/homelab-thing" && backlog add 'guessed' </dev/null >/dev/null)
    expect "$(tail -n 1 "$LOG" | cut -d' ' -f3)" "o/nixos-issues" "the cwd picks the project by its match words"
    expect "$(cd "$PWD/dev/homelab-thing" && backlog projects | head -n 2 | tr '\n' ' ')" "nixos dots " \
      "projects lists the guess, then the most recent"

    before=$(wc -l <"$LOG")
    expect "$(backlog add open 'leak' </dev/null 2>&1 || echo "rc=$?")" \
      "backlog: refused: o/open is public; set public_ok: true in $BACKLOG_CONFIG to allow it"$'\n'"rc=1" \
      "a public repo without public_ok is refused"
    expect "$(wc -l <"$LOG")" "$before" "a refused idea files nothing"
    expect "$([ -e "$queue" ] && echo queued || echo none)" none "a refused idea is not queued"

    backlog add openok 'fine' </dev/null >/dev/null
    expect "$(tail -n 1 "$LOG")" "create --repo o/openok --title fine --body  --label idea" \
      "public_ok allows a public repo, and labels override the default"

    printf 'projects:\n  - name: x\n    repo: xo/dots-issues\n' >"$PWD/x.yaml"
    touch "$FAKE/public/xo_dots-issues"
    expect "$(BACKLOG_CONFIG=$PWD/x.yaml backlog add x 'leak' </dev/null 2>&1 | cut -d' ' -f1-3 || true)" \
      "backlog: refused: xo/dots-issues" "a cached private repo doesn't vouch for one whose name ends the same"

    mkdir -p "$PWD/elsewhere"
    expect "$(cd "$PWD/elsewhere" && backlog add 'fallback' </dev/null 2>&1 >/dev/null)" \
      "backlog: nothing matches $PWD/elsewhere; using the most recent project, openok" \
      "with no match the CLI falls back to the most recent project and says so"

    calls=$(wc -l <"$FAKE/api-calls")
    backlog add nixos 'again' </dev/null >/dev/null
    expect "$(wc -l <"$FAKE/api-calls")" "$calls" "a repo's visibility is cached"

    touch "$FAKE/offline"
    expect "$(backlog add --notify nixos 'offline idea // b' </dev/null 2>/dev/null; echo "rc=$?")" "rc=0" \
      "an offline add succeeds by queueing"
    expect "$(jq -r '"\(.repo) \(.title) \(.body)"' "$queue")" "o/nixos-issues offline idea b" "the idea is queued"
    expect "$(tail -n 1 "$FAKE/notes")" "notify -a backlog -u normal backlog: queued (offline) offline idea" \
      "offline is a normal-urgency notification"
    backlog flush
    expect "$(wc -l <"$queue")" 1 "a flush while offline keeps the line"
    rm "$FAKE/offline"
    expect "$(backlog flush)" "https://github.com/o/nixos-issues/issues/11" "a flush back online files it"
    expect "$([ -e "$queue" ] && echo queued || echo none)" none "and empties the queue"

    touch "$FAKE/broken"
    backlog add --notify dots 'broken' </dev/null >/dev/null 2>&1 || true
    expect "$(tail -n 1 "$FAKE/notes" | cut -d' ' -f1-6)" "notify -a backlog -u critical backlog:" \
      "any other failure is critical"
    backlog flush 2>/dev/null
    backlog flush 2>/dev/null
    expect "$(jq -r .fails "$queue")" 3 "each failed flush counts against the line"
    expect "$(grep -c 'failed' "$FAKE/notes" || true)" 0 "a quiet flush can't raise the notification"
    backlog flush --notify 2>/dev/null
    expect "$(grep -c 'failed 4 times' "$FAKE/notes")" 1 "the next notifying run past the limit raises it"
    backlog flush --notify 2>/dev/null
    expect "$(grep -c 'failed' "$FAKE/notes")" 1 "and only once"
    expect "$(backlog queue | cut -d' ' -f3-)" "o/dots-issues  broken  (failed 5x)" "queue lists the line"
    rm "$FAKE/broken"
    backlog add dots 'next' </dev/null >/dev/null
    expect "$(tail -n 2 "$LOG" | cut -d' ' -f5 | tr '\n' ' ')" "broken next " "a capture flushes the queue first"

    printf 'needs-triage\n' >"$FAKE/labels"
    : >"$LOG"
    backlog setup >/dev/null
    expect "$(sort "$LOG" | tr '\n' ' ')" \
      "label capture o/dots-issues label capture o/nixos-issues label capture o/open label idea o/openok " \
      "setup creates only the missing labels in each repo"

    printf 'PNG1' >"$PWD/shot.png"
    : >"$LOG"
    expect "$(backlog add --image "$PWD/shot.png" nixos 'x' </dev/null 2>&1 || echo "rc=$?")" \
      "backlog: --image needs attachments_repo: OWNER/NAME in $BACKLOG_CONFIG"$'\n'"rc=1" \
      "--image without attachments_repo is refused"
    expect "$(cat "$LOG")" "" "and nothing is uploaded or filed"

    echo 'attachments_repo: o/attach' >>"$BACKLOG_CONFIG"
    day=$(date -u +%Y-%m-%d)
    raw() { echo "https://github.com/o/attach/blob/main/$day/$(sha256sum "$1" | cut -c1-16).png?raw=true"; }
    url1=$(raw "$PWD/shot.png")
    backlog add --image "$PWD/shot.png" nixos 'shot // look' </dev/null >/dev/null
    expect "$(cat "$FAKE/uploads/o/attach/$day/"*.png)" PNG1 "the image is committed to the attachments repo"
    expect "$(tail -n 3 "$LOG")" \
      "create --repo o/nixos-issues --title shot --body look"$'\n\n'"![image]($url1) --label needs-triage --label capture" \
      "and embedded at the end of the body by its raw URL"

    backlog add --image "$PWD/shot.png" dots 'again' </dev/null >/dev/null
    expect "$(tail -n 1 "$LOG")" "create --repo o/dots-issues --title again --body ![image]($url1) --label needs-triage --label capture" \
      "an image already uploaded is reused"

    : >"$LOG"
    expect "$(backlog upload "$PWD/shot.png")" "$url1" "upload prints an uploaded image's embed URL"
    printf 'PNG3' >"$PWD/three.png"
    expect "$(backlog upload "$PWD/three.png")" "$(raw "$PWD/three.png")" "and uploads a new one"
    expect "$(grep -c create "$LOG" || true)" 0 "without filing an issue"
    expect "$(backlog upload "$PWD/nope.png" 2>&1 || echo "rc=$?")" "backlog: no readable image at $PWD/nope.png"$'\n'"rc=1" \
      "upload refuses a missing file"
    expect "$(backlog add --help nixos | head -n 1)" 'backlog add [--image FILE] [PROJECT] "TITLE // BODY"' \
      "add --help prints usage"
    expect "$(grep -c create "$LOG" || true)" 0 "instead of filing an issue titled --help"

    mkdir -p "$FAKE/issues" "$PWD/got"
    jq -n --arg u "$url1" --arg t "$(raw "$PWD/three.png")" '{
      body: "look ![image](\($u))\n![image](\($u)) <img alt=\"x\" src=\"https://example.com/a.png\">",
      comments: [{body: "<img width=\"9\" src=\"\($t | sub("[?].*"; ""))\">"}]}' >"$FAKE/issues/7.json"
    : >"$LOG"
    top=$PWD
    got=$(cd "$top/dev/homelab-thing" && backlog fetch 7 "$top/got" 2>"$top/err")
    expect "$got" \
      "$PWD/got/$(basename "''${url1%%\?*}")"$'\n'"$PWD/got/$(basename "$(raw "$PWD/three.png" | sed 's/?.*//')")" \
      "fetch saves each image embedded in the body and comments once, and prints its path"
    expect "$(xargs cat <<<"$got")" "PNG1PNG3" "with the uploaded bytes"
    expect "$(grep -c fetch "$LOG")" 2 "fetching a repeated embed once"
    expect "$(cat "$PWD/err")" "backlog: skipped https://example.com/a.png: not a GitHub file" \
      "and skips an image hosted elsewhere, saying so"
    echo '{"body": "no pictures, see https://github.com/o/attach/blob/main/x.png", "comments": []}' >"$FAKE/issues/8.json"
    expect "$(backlog fetch --project nixos 8 "$PWD/none" 2>&1; echo "rc=$?")" \
      "backlog: o/nixos-issues#8 embeds no images"$'\n'"rc=0" "an issue without images exits 0 and says so"
    expect "$([ -e "$PWD/none" ] && echo made || echo none)" none "creating no directory"
    jq -n '{body: "![x](https://github.com/o/attach/blob/main/gone.png)", comments: []}' >"$FAKE/issues/9.json"
    expect "$(backlog fetch --project nixos 9 "$PWD/got" 2>&1 >/dev/null || echo "rc=$?")" \
      "backlog: can't fetch https://github.com/o/attach/blob/main/gone.png: gh: Not Found (HTTP 404)"$'\n'"rc=1" \
      "a failed download fails the fetch"
    expect "$(ls "$PWD/got" | grep -c part || true)" 0 "leaving no partial file"
    expect "$(backlog fetch --project nixos 99 2>&1 || echo "rc=$?")" \
      "backlog: can't read o/nixos-issues#99: GraphQL: Could not resolve to an issue with the number of 99."$'\n'"rc=1" \
      "an unknown issue fails"

    long=$(printf 'word %.0s' $(seq 100))
    jq -n --arg long "$long" --arg day "$(date -u -d '-3 days' +%Y-%m-%dT%H:%M:%SZ)" '[
      {number: 12, title: "short one", body: "> *generated by AI*\n\n## Heading\n**Bold** `code`\n  second   line",
       labels: [{name: "needs-triage"}, {name: "dots"}], comments: [{body: "a"}, {body: "b"}], createdAt: $day},
      {number: 13, title: ("long " * 60), body: $long, labels: [], comments: [], createdAt: $day},
      {number: 14, title: "no body", body: "", labels: [], comments: [], createdAt: $day}]' >"$FAKE/list.json"
    : >"$LOG"
    list=$(backlog triage-list --project dots --label needs-triage --label dots)
    expect "$(cat "$LOG")" \
      "list --repo o/dots-issues --state open --limit 1000 --label needs-triage --label dots --json number,title,body,labels,comments,createdAt" \
      "triage-list asks for every open issue, passing each --label on"
    expect "$(sed -n 1p <<<"$list")" "#12 [needs-triage,dots] 3d 2c short one — Bold code second line" \
      "one line per issue: number, labels, age, comments, title and the body without quotes, headings or markup"
    expect "$(sed -n 3p <<<"$list")" "#14 [] 3d 0c no body" "an empty body adds nothing"
    expect "$(jq -Rr 'select(length >= 200)' <<<"$list")" "" \
      "every line stays under 200 characters"
    expect "$(sed -n 2p <<<"$list" | grep -c '…$')" 1 "a cut line ends in an ellipsis"

    printf 'PNG2' >"$PWD/two.png"
    url2=$(raw "$PWD/two.png")
    touch "$FAKE/offline"
    backlog add --image "$PWD/two.png" nixos 'later' </dev/null 2>/dev/null
    expect "$(cat "$(jq -r .image "$queue")")" PNG2 "offline, the image is copied into the state dir beside the queued line"
    rm "$PWD/two.png" "$FAKE/offline"
    backlog flush >/dev/null
    expect "$(tail -n 1 "$LOG")" "create --repo o/nixos-issues --title later --body ![image]($url2) --label needs-triage --label capture" \
      "a flush uploads the copy and files the line with it, after the original is gone"
    expect "$(ls -A "$HOME/.local/state/backlog/images")" "" "and removes the copy"

    touch "$FAKE/public/o_attach"
    rm "$HOME/.local/state/backlog/visibility"
    expect "$(backlog add --image "$PWD/shot.png" dots 'leak' </dev/null 2>&1 >/dev/null || true)" \
      "backlog: queued after an error: o/attach is public; attachments_repo must be private" \
      "a public attachments repo is never uploaded to"
    expect "$(tail -n 1 "$LOG")" "create --repo o/nixos-issues --title later --body ![image]($url2) --label needs-triage --label capture" \
      "nor is the issue filed without its image"
    rm "$FAKE/public/o_attach" "$queue" "$HOME/.local/state/backlog/visibility"
    rm -r "$HOME/.local/state/backlog/images"

    mkdir -p "$FAKE/missing"
    touch "$FAKE/missing/o_attach"
    : >"$LOG"
    expect "$(backlog setup | grep o/attach)" "o/attach: created (private)" "setup creates a missing attachments repo"
    expect "$(grep '^repo' "$LOG")" "repo create o/attach --private" "as private"
    rm "$FAKE/missing/o_attach"
    expect "$(backlog setup | grep o/attach)" "o/attach: exists" "and leaves an existing one"

    # The prompt runs last: the add it starts is backgrounded, so its log lines land late.
    record=$HOME/.local/state/repeat/last
    images=$HOME/.local/state/backlog/images
    drafts=$HOME/.local/state/backlog/drafts
    filed() {
      for _ in $(seq 100); do grep -q "title $1 " "$LOG" && return 0; sleep 0.1; done
    }
    # capture PROJECT HOW TEXT: one prompt for PROJECT ("" picks with $FAKE/answers), its nvim leaving as HOW with TEXT.
    capture() {
      rm -f "$FAKE/fuzzel-n" "$FAKE/fuzzel-list" "$FAKE/fuzzel-prompts" "$FAKE/seen"
      printf '%s\n%s' "$2" "$3" >"$FAKE/edit"
      backlog prompt ''${1:+"$1"}
    }
    draft() { if [ -e "$drafts/$1" ]; then cat "$drafts/$1"; else echo none; fi; }
    pics() { find "$images" -type f | wc -l; }

    printf 'PNGA' >"$FAKE/a.png"
    printf 'PNGB' >"$FAKE/b.png"
    printf 'PNGC' >"$FAKE/c.png"

    capture dots draft 'no'
    expect "$([ -e "$record" ] && echo recorded || echo none)" none "leaving with a draft records nothing"
    expect "$(cat "$FAKE/wezterm-args" | cut -d' ' -f1-4)" "start --always-new-process --class backlog-capture" \
      "the editor opens in a backlog-capture window"
    expect "$(cat "$FAKE/nvim-env")" "BACKLOG_DRAFT BACKLOG_IMAGES BACKLOG_PROJECT BACKLOG_RESULT " "telling nvim where things go"
    rm "$drafts/dots"

    : >"$LOG"
    printf '0\n' >"$FAKE/answers"
    capture "" file "multi title"$'\n'"first line"$'\n\n'"- item **md**"$'\n'"    code"
    filed multi
    expect "$(tail -n 5 "$LOG")" \
      "create --repo o/dots-issues --title multi title --body first line"$'\n\n'"- item **md**"$'\n'"    code --label needs-triage --label capture" \
      "the first line is the title and the rest the body, Markdown kept"
    expect "$(cat "$FAKE/seen")" "" "a project without a draft opens an empty buffer"
    expect "$(tr '\0' ' ' <"$record")" "backlog prompt dots " "a filed capture records the editor for its project"
    capture dots file "only a title"
    filed only
    expect "$(tail -n 1 "$LOG")" "create --repo o/dots-issues --title only a title --body  --label needs-triage --label capture" \
      "a title-only buffer files an empty body"
    capture nixos file "again"
    filed again
    expect "$(tr '\0' ' ' <"$record")" "backlog prompt nixos " "the next filed capture overwrites the record"

    before=$(wc -l <"$LOG")
    capture dots file $'\n  \n'
    sleep 0.5
    expect "$(wc -l <"$LOG")" "$before" "an empty buffer files nothing"
    expect "$(draft dots)" none "and leaves no draft"

    rm -f "$FAKE/wezterm-args"
    printf 'RCLICK\n' >"$FAKE/answers"
    capture "" file "never"
    expect "$([ -e "$FAKE/wezterm-args" ] && echo opened || echo none)" none "cancelling the picker opens no editor"

    : >"$FAKE/notes"
    rm -f "$FAKE/wezterm-args"
    capture removed file "never"
    expect "$(cat "$FAKE/notes")" "notify -a backlog backlog: no project removed it is no longer in $BACKLOG_CONFIG" \
      "a replay for a project gone from the config notifies"
    expect "$([ -e "$FAKE/wezterm-args" ] && echo opened || echo none)" none "and opens no editor"

    # Drafts: :q! keeps the text per project, reopened in the editor and marked in the picker.
    text="foo // bar \"q\" ✓"$'\n\n'"second  line"
    capture openok draft "$text"
    expect "$(draft openok)" "$text" "leaving without filing keeps the text as the project's draft"
    printf '0\n' >"$FAKE/answers"
    capture "" draft "$text"
    expect "$(tr '\n' '|' <"$FAKE/fuzzel-list")" "openok ✎|$(backlog projects | grep -vx openok | tr '\n' '|')" \
      "a project with a draft leads the picker, marked"
    expect "$(cat "$FAKE/nvim-projects" | tail -n 1)" openok "picking it opens its editor by its bare name"
    expect "$(cat "$FAKE/seen")" "$text" "with the draft in it"
    capture openok crash ""
    expect "$(draft openok)" "$text" "an editor that never says how it left keeps the draft"
    capture openok file "$text"
    filed foo
    expect "$(draft openok)" none "filing clears the draft"
    capture dots draft keep
    capture nixos draft mine
    capture dots file ""
    expect "$(cat "$FAKE/seen")" keep "the editor opens with its own project's draft"
    expect "$(draft dots)" none "an emptied buffer discards the draft"
    expect "$(draft nixos)" mine "and leaves another project's"
    rm "$drafts/nixos"

    capture dots draft "cli"
    backlog add dots 'from the cli' </dev/null >/dev/null
    expect "$(draft dots)" cli "the CLI's add leaves drafts alone"
    rm "$drafts/dots"

    capture open file "secret"$'\n'"s"
    for _ in $(seq 100); do [ -e "$drafts/open" ] && break; sleep 0.1; done
    expect "$(draft open)" "secret"$'\n'"s" "text the repo refuses becomes the draft again"
    rm "$drafts/open"

    # Images: pasted into the buffer as local paths, uploaded and swapped for their URLs on filing.
    capture nixos file "two pics"$'\n'"first @IMG:a.png@ mid"$'\n'"@DROP:c.png@@IMG:b.png@ end"
    filed two
    expect "$(grep -A2 'title two pics' "$LOG")" \
      "create --repo o/nixos-issues --title two pics --body first ![image]($(raw "$FAKE/a.png")) mid"$'\n'"![image]($(raw "$FAKE/b.png")) end --label needs-triage --label capture" \
      "each pasted image is uploaded and embedded where it was pasted"
    expect "$(pics)" 0 "and the local copies, the dropped one too, are removed"

    capture nixos draft "pic draft"$'\n'"@IMG:a.png@"
    expect "$(pics)" 1 "a draft keeps its pasted image"
    capture nixos file ""
    expect "$(pics)" 0 "discarding the draft removes it"

    touch "$FAKE/offline"
    capture nixos file "offline pic"$'\n'"@IMG:c.png@"
    for _ in $(seq 100); do grep -q 'offline pic' "$queue" 2>/dev/null && break; sleep 0.1; done
    expect "$(jq -r .title "$queue")" "offline pic" "offline, a capture with an image is queued"
    expect "$(cat "$(jq -r '.body | capture("\\((?<p>/[^)]+)\\)").p' "$queue")")" PNGC "its image kept beside it"
    rm "$FAKE/offline"
    backlog flush >/dev/null
    expect "$(tail -n 1 "$LOG")" \
      "create --repo o/nixos-issues --title offline pic --body ![image]($(raw "$FAKE/c.png")) --label needs-triage --label capture" \
      "a flush back online files it with the image"
    expect "$(pics)" 0 "and removes the copy"

    : >"$FAKE/notes"
    : >"$LOG"
    BACKLOG_CONFIG=$PWD/x.yaml capture x file "no repo"$'\n'"@IMG:a.png@"
    for _ in $(seq 100); do [ -e "$drafts/x" ] && break; sleep 0.1; done
    expect "$(grep -c 'pasted images need attachments_repo' "$FAKE/notes")" 1 "without an attachments repo a pasted image says so"
    expect "$(cat "$LOG")" "" "nothing is uploaded or filed"
    expect "$(head -n 1 "$drafts/x")" "no repo" "the text goes back to the draft"
    expect "$(pics)" 1 "with its image"

    if [ "$fail" != 0 ]; then exit 1; fi
    touch $out
  ''
