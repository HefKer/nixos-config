#!/bin/bash
# PreToolUse Bash hook: rejects `git commit --amend` while HEAD is a merge commit, which in a batch worktree is the start commit an amend after a rejected commit would rewrite.
# Reads the hook JSON payload on stdin; the repo is `git -C <dir>`'s or `--git-dir`'s, else the last `cd <dir>` before it, else the payload's cwd.

payload=$(cat)
case "$payload" in
*commit*--amend*) ;;
*) exit 0 ;;
esac
cmd=$(jq -r '.tool_input.command // empty' <<<"$payload" 2>/dev/null)
cwd=$(jq -r '.cwd // empty' <<<"$payload" 2>/dev/null)
[ -n "$cwd" ] || cwd=$PWD

# resolve BASE PATH: PATH with ~ expanded, made absolute against BASE.
resolve() {
	local d=${2/#\~/$HOME}
	[[ $d == /* ]] && echo "$d" || echo "$1/$d"
}

# One command per line, split at separators outside quotes; quote characters are dropped.
split() {
	awk '{
		q = ""; out = ""
		for (i = 1; i <= length($0); i++) {
			c = substr($0, i, 1)
			if (q != "") { if (c == q) q = ""; else out = out c; continue }
			if (c == "\"" || c == "'"'"'") { q = c; continue }
			if (index(";&|()", c)) { print out; out = ""; continue }
			out = out c
		}
		print out
	}' <<<"$1"
}

dir=$cwd
while IFS= read -r seg; do
	read -ra words <<<"$seg"
	i=0
	while [[ ${words[i]} =~ ^[A-Za-z_][A-Za-z0-9_]*= || ${words[i]} == command || ${words[i]} == env ]]; do ((i++)); done
	if [ "${words[i]}" = cd ] && [ -n "${words[i + 1]}" ]; then
		dir=$(resolve "$dir" "${words[i + 1]}")
		continue
	fi
	[ "${words[i]}" = git ] || continue
	[[ " ${words[*]} " == *" --amend "* ]] || continue
	repo=(-C "$dir")
	is_commit=0
	for ((i++; i < ${#words[@]}; i++)); do
		w=${words[i]}
		case "$w" in
		-C)
			repo=(-C "$(resolve "${repo[1]}" "${words[i + 1]}")")
			((i++))
			;;
		--git-dir=*) repo=(--git-dir="$(resolve "$dir" "${w#--git-dir=}")") ;;
		-c | --git-dir | --work-tree | --namespace) ((i++)) ;;
		-*) ;;
		commit)
			is_commit=1
			break
			;;
		*) break ;;
		esac
	done
	[ $is_commit = 1 ] || continue
	if git "${repo[@]}" rev-parse -q --verify 'HEAD^2' >/dev/null 2>&1; then
		echo "Blocked: HEAD (${repo[*]}) is a merge commit, so --amend would rewrite the merge (in a batch worktree, the start commit). If the pre-commit hook just rejected a commit, nothing was committed: fix the failure and run git commit again, without --amend. To amend a merge on purpose, run git commit --amend in your own terminal." >&2
		exit 2
	fi
done < <(split "$cmd")
exit 0
