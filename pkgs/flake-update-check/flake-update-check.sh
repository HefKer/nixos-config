usage() {
  cat <<'EOF'
Usage: flake-update-check [--repo DIR] [--keep N] [--break] [--no-toast] [INPUT...]

Bumps flake.lock (only INPUTs, if given) in a scratch worktree of DIR's main,
runs `nix flake check` and builds every nixosConfigurations host, then writes a
report to $XDG_STATE_HOME/flake-update-check/<time>/ and points the local
branch flake-update at a commit holding the bumped lock if every step passed
(otherwise the branch is deleted).

  --repo DIR   repository to check (default: $FLAKE_UPDATE_CHECK_REPO)
  --keep N     reports kept (default: 10)
  --break      test run: builds hosts with a nonexistent option set, so
               evaluation fails at the first host build; runs even when no
               input changed
  --no-toast   skip the DMS toast
EOF
}

repo=${FLAKE_UPDATE_CHECK_REPO:-}
keep=10
break_build=0
toast=1
inputs=()
while [ $# -gt 0 ]; do
  case $1 in
    --repo | --keep)
      [ $# -ge 2 ] || { usage >&2; exit 2; }
      if [ "$1" = --repo ]; then repo=$2; else keep=$2; fi
      shift 2
      ;;
    --break) break_build=1; shift ;;
    --no-toast) toast=0; shift ;;
    -h | --help) usage; exit 0 ;;
    -*) usage >&2; exit 2 ;;
    *) inputs+=("$1"); shift ;;
  esac
done
[ -n "$repo" ] && [[ $keep =~ ^[1-9][0-9]*$ ]] || { usage >&2; exit 2; }
repo=$(git -C "$repo" rev-parse --path-format=absolute --git-common-dir)
repo=${repo%/.git}

state=${XDG_STATE_HOME:-$HOME/.local/state}/flake-update-check
mkdir -p "$state"
exec 9>"$state/lock"
flock -n 9 || { echo "flake-update-check: another run holds $state/lock" >&2; exit 1; }

report=$(mktemp -d "$state/$(date +%Y-%m-%dT%H%M%S)-XXXX")
mkdir "$report/logs"
ln -sfn "$report" "$state/latest"

scratch=$(mktemp -d)
tree=$scratch/tree
cleanup() {
  git -C "$repo" worktree remove --force "$tree" 2>/dev/null || true
  git -C "$repo" worktree prune
  rm -rf "$scratch"
}
trap cleanup EXIT

steps=()
failed=""
network=0

offline() {
  grep -qiE "unable to download|could not resolve host|couldn.t resolve host|failed to connect|network is unreachable|connection timed out|temporary failure in name resolution|don't have internet access" "$1"
}

# run NAME CMD...: logs to logs/NAME.log, records ok/FAILED, and returns the command's status.
run() {
  local name=$1 log=$report/logs/$1.log
  shift
  echo "== $name" >&2
  if "$@" >"$log" 2>&1; then
    steps+=("ok      $name")
  else
    steps+=("FAILED  $name")
    failed=$name
    if offline "$log"; then network=1; fi
    return 1
  fi
}

finish() {
  local result=$1 warnings=$report/warnings.txt
  # flake-update only ever holds a bump that passed, so a stale or failed one can't be merged by mistake.
  if [[ $result != passed ]] && git -C "$repo" rev-parse -q --verify refs/heads/flake-update >/dev/null; then
    if git -C "$repo" branch -D flake-update >>"$report/logs/worktree.log" 2>&1; then
      steps+=("ok      branch flake-update removed: no passing bump this run")
    else
      steps+=("FAILED  branch flake-update not removed (see logs/worktree.log)")
    fi
  fi
  # The scratch tree stays dirty until the commit, and the bump itself announces the lock update; neither is a finding.
  cat "$report"/logs/*.log 2>/dev/null |
    sed 's/\x1b\[[0-9;]*m//g' |
    grep -E '(^|trace: |evaluation )warning:' |
    grep -vE "^warning: (Git tree '.*' is dirty|updating lock file )" |
    sort -u >"$warnings" || true
  local count
  count=$(wc -l <"$warnings")
  local plural=s
  [ "$count" = 1 ] && plural=""
  [ "$result" = passed ] && result="passed with $count warning$plural"

  {
    echo "flake-update-check $(basename "$report")"
    echo "repo: $repo, base: main @ $base"
    echo "result: $result"
    echo
    echo "## Inputs"
    if [ -s "$report/inputs.txt" ]; then
      cat "$report/inputs.txt"
    elif [ -e "$report/inputs.txt" ]; then
      echo "(no changes)"
    else
      echo "(not compared)"
    fi
    echo
    echo "## Steps"
    printf '%s\n' "${steps[@]}"
    echo
    echo "## Warnings ($count)"
    cat "$warnings"
    if [ -n "$failed" ]; then
      echo
      echo "## Failure log: $failed (last 100 lines; full log in logs/$failed.log)"
      tail -n 100 "$report/logs/$failed.log"
    fi
  } >"$report/report.txt"

  find "$state" -mindepth 1 -maxdepth 1 -type d -name '20*' | sort -r | tail -n +"$((keep + 1))" | xargs -r rm -rf

  echo "flake-update-check: $result, report $report/report.txt"
  if [ "$toast" = 1 ]; then
    local kind=infoWith
    case $result in
      passed*) [ "$count" = 0 ] || kind=warnWith ;;
      "no updates") ;;
      failed*)
        kind=errorWith
        # A notification with a button that hands the report to Claude; through bash by path, as a unit's PATH has none.
        "$BASH" "$repo/dots/scripts/build-failed" "The weekly flake update check" "$report/report.txt" && return
        ;;
      *) kind=errorWith ;;
    esac
    dms ipc call toast "$kind" "Flake update: $result" "$report/report.txt" "" flake-update-check >/dev/null 2>&1 || true
  fi
}

base=$(git -C "$repo" rev-parse --short main 2>/dev/null) || base="?"
if ! run worktree git -C "$repo" worktree add --detach "$tree" main; then
  finish "failed at worktree"
  exit 1
fi
cp "$tree/flake.lock" "$report/flake.lock.old"

if ! run update nix flake update --flake "$tree" "${inputs[@]}"; then
  if [ "$network" = 1 ]; then finish "network failure at update"; else finish "failed at update"; fi
  exit 1
fi
# Offline, nix flake update falls back to cached sources and still succeeds, which would pass a stale lock off as current.
if grep -qiE "using cached version|don't have internet access" "$report/logs/update.log"; then
  failed=update
  steps[-1]="FAILED  update: offline, nix fell back to cached sources"
  finish "network failure at update"
  exit 1
fi
cp "$tree/flake.lock" "$report/flake.lock.new"
jq -r -n --slurpfile old "$report/flake.lock.old" --slurpfile new "$report/flake.lock.new" -f @lockDiff@ >"$report/inputs.txt"

if [ ! -s "$report/inputs.txt" ] && [ "$break_build" = 0 ]; then
  finish "no updates"
  exit 0
fi

hosts() {
  nix eval --json "$tree#nixosConfigurations" --apply builtins.attrNames | jq -r '.[]' >"$report/hosts.txt"
}
build() {
  if [ "$break_build" = 1 ]; then
    nix build --no-link --impure --expr "((builtins.getFlake \"$tree\").nixosConfigurations.$1.extendModules { modules = [ { flake-update-check.break = true; } ]; }).config.system.build.toplevel"
  else
    nix build --no-link "$tree#nixosConfigurations.$1.config.system.build.toplevel"
  fi
}

status=0
if run check nix flake check "$tree" && run hosts hosts; then
  mapfile -t hostnames <"$report/hosts.txt"
  for host in "${hostnames[@]}"; do
    run "build-$host" build "$host" || { status=1; break; }
  done
else
  status=1
fi

if [ "$status" = 0 ]; then
  result=passed
elif [ "$network" = 1 ]; then
  result="network failure at $failed"
else
  result="failed at $failed"
fi

if [ "$status" = 0 ] && [ -s "$report/inputs.txt" ]; then
  # Hooks and signing are skipped: the checks above already ran, and a timer has no agent to sign with.
  if git -C "$tree" -c commit.gpgsign=false commit --no-verify -q \
    -m "flake.lock: update inputs" -m "$(cat "$report/inputs.txt")" flake.lock >>"$report/logs/worktree.log" 2>&1 &&
    git -C "$tree" branch -f flake-update HEAD >>"$report/logs/worktree.log" 2>&1; then
    steps+=("ok      branch flake-update")
  else
    steps+=("FAILED  branch flake-update (see logs/worktree.log)")
  fi
fi

finish "$result"
exit "$status"
