#!/bin/bash
# PreToolUse Bash hook: rejects `git commit --amend` while HEAD is a merge commit.
# After a pre-commit rejection nothing was committed, so the amend rewrites the start commit, which in a batch worktree is the integration merge.
# Reads the hook JSON payload on stdin; the repo is `git -C <dir>`'s, else the last `cd <dir>` before it, else the payload's cwd.

payload=$(cat)
case "$payload" in
*commit*--amend*) ;;
*) exit 0 ;;
esac
cmd=$(jq -r '.tool_input.command // empty' <<<"$payload" 2>/dev/null)
cwd=$(jq -r '.cwd // empty' <<<"$payload" 2>/dev/null)
[ -n "$cwd" ] || cwd=$PWD

# Each command up to the next separator, so a quoted --amend in another command's argument doesn't count.
dir=$cwd
while IFS= read -r seg; do
	seg=${seg#"${seg%%[![:space:]]*}"}
	if [[ $seg =~ ^cd[[:space:]]+([^[:space:]]+) ]]; then
		d=${BASH_REMATCH[1]//[\"\']/}
		d=${d/#\~/$HOME}
		[[ $d == /* ]] && dir=$d || dir=$dir/$d
		continue
	fi
	[[ $seg =~ ^git[[:space:]] ]] || continue
	[[ $seg =~ [[:space:]]--amend([[:space:]]|$) ]] || continue
	repo=$dir
	rest=${seg#git}
	is_commit=0
	read -ra words <<<"$rest"
	for ((i = 0; i < ${#words[@]}; i++)); do
		w=${words[i]}
		case "$w" in
		-C)
			d=${words[i + 1]//[\"\']/}
			d=${d/#\~/$HOME}
			[[ $d == /* ]] && repo=$d || repo=$repo/$d
			((i++))
			;;
		-c) ((i++)) ;;
		-*) ;;
		commit)
			is_commit=1
			break
			;;
		*) break ;;
		esac
	done
	[ $is_commit = 1 ] || continue
	if git -C "$repo" rev-parse -q --verify 'HEAD^2' >/dev/null 2>&1; then
		echo "Blocked: HEAD in $repo is a merge commit, so --amend would rewrite the merge (in a batch worktree, the start commit). If the pre-commit hook just rejected a commit, nothing was committed: fix the failure and run git commit again, without --amend." >&2
		exit 2
	fi
done < <(sed -E 's/(&&|\|\||[;&|()])/\n/g' <<<"$cmd")
exit 0
