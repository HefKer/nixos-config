#!/bin/bash
# PreToolUse Bash hook: in the shared main checkout ($CLAUDE_SHARED_CHECKOUT, default ~/nixos), where other sessions edit too, rejects git commands that sweep in every change:
# `git commit -a`/`--all`, and `git add -A`/`--all`/`-u`/`--update` without a pathspec or `git add .` at the repo root, `git add :/`. Linked worktrees, each one session's, pass.
# Reads the hook JSON payload on stdin; the repo is `git -C <dir>`'s or `--git-dir`'s, else the last `cd <dir>` before it, else the payload's cwd.

# Bytewise: ${s:i:1} is then constant-time, so a long heredoc message tokenizes in linear time.
export LC_ALL=C
payload=$(cat)
case "$payload" in
*git*commit* | *git*add*) ;;
*) exit 0 ;;
esac
cmd=$(jq -r '.tool_input.command // empty' <<<"$payload" 2>/dev/null)
cwd=$(jq -r '.cwd // empty' <<<"$payload" 2>/dev/null)
[ -n "$cwd" ] || cwd=$PWD
shared=$(realpath -m "${CLAUDE_SHARED_CHECKOUT:-$HOME/nixos}/.git")

# resolve BASE PATH: PATH with ~ expanded, made absolute against BASE.
resolve() {
	local d=${2/#\~/$HOME}
	[[ $d == /* ]] && echo "$d" || echo "$1/$d"
}

# Fills segs: one entry per command, split at ; & | ( ) and newlines outside quotes, its words joined by \x1f with quotes removed,
# so a quoted commit message stays one word.
segs=()
tokenize() {
	local s=$1 c q='' w='' started=0 seg='' i
	flush() {
		[ $started = 1 ] && seg+=${seg:+$'\x1f'}$w
		w='' started=0
	}
	for ((i = 0; i < ${#s}; i++)); do
		c=${s:i:1}
		if [ -n "$q" ]; then
			if [ "$c" = "$q" ]; then
				q=''
			elif [ "$q" = '"' ] && [ "$c" = $'\\' ]; then
				((i++))
				w+=${s:i:1}
			else
				w+=$c
			fi
			continue
		fi
		case "$c" in
		\' | \") q=$c started=1 ;;
		\\)
			((i++))
			[ "${s:i:1}" = $'\n' ] && continue
			w+=${s:i:1} started=1
			;;
		' ' | $'\t') flush ;;
		';' | '&' | '|' | '(' | ')' | $'\n')
			flush
			segs+=("$seg")
			seg=''
			;;
		*) w+=$c started=1 ;;
		esac
	done
	flush
	segs+=("$seg")
}
tokenize "$cmd"

deny() {
	echo "Blocked: $1 in the shared main checkout (${shared%/.git}) would take other sessions' edits too. Commit only the paths you edited: git commit -m '…' -- <paths> (or git add <paths> first). Linked worktrees are not restricted." >&2
	exit 2
}

dir=$cwd
for seg in "${segs[@]}"; do
	IFS=$'\x1f' read -ra words <<<"$seg"
	i=0
	while [[ ${words[i]} =~ ^[A-Za-z_][A-Za-z0-9_]*= || ${words[i]} == command || ${words[i]} == env ]]; do ((i++)); done
	if [ "${words[i]}" = cd ] && [ -n "${words[i + 1]}" ]; then
		dir=$(resolve "$dir" "${words[i + 1]}")
		continue
	fi
	[ "${words[i]}" = git ] || continue
	repo=(-C "$dir")
	sub=''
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
		*)
			sub=$w
			break
			;;
		esac
	done
	[ "$sub" = commit ] || [ "$sub" = add ] || continue

	# Parse the subcommand's options: all = -a/-A/--all, update = add's -u, paths = the pathspecs.
	all=0 update=0 paths=() endopts=0
	for ((i++; i < ${#words[@]}; i++)); do
		w=${words[i]}
		if [ $endopts = 1 ]; then
			paths+=("$w")
			continue
		fi
		case "$w" in
		--) endopts=1 ;;
		--all) all=1 ;;
		--update) [ "$sub" = add ] && update=1 ;;
		--pathspec-from-file | --pathspec-from-file=*)
			paths+=(file)
			[[ $w == *=* ]] || ((i++))
			;;
		--author | --date | --file | --message | --reuse-message | --reedit-message | --fixup | --squash | --template | --cleanup | --trailer) ((i++)) ;;
		--*) ;;
		-?*)
			# A short-option cluster: -am is -a -m; commit's -m -F -c -C -t take the rest, or the next word, as their argument.
			for ((k = 1; k < ${#w}; k++)); do
				c=${w:k:1}
				if [ "$sub" = commit ]; then
					[ "$c" = a ] && all=1
					if [[ $c == [mFcCt] ]]; then
						((k == ${#w} - 1)) && ((i++))
						break
					fi
				else
					[ "$c" = A ] && all=1
					[ "$c" = u ] && update=1
				fi
			done
			;;
		*) paths+=("$w") ;;
		esac
	done

	# Only the configured repo's main checkout: there the git dir is the common dir.
	rp=$(git "${repo[@]}" rev-parse --path-format=absolute --git-dir --git-common-dir --show-prefix 2>/dev/null) || continue
	mapfile -t rp <<<"$rp"
	[ "${rp[0]}" = "${rp[1]}" ] && [ "$(realpath -m "${rp[1]}")" = "$shared" ] || continue

	if [ "$sub" = commit ]; then
		[ $all = 1 ] && deny "git commit -a"
		continue
	fi
	((all || update)) && [ ${#paths[@]} = 0 ] && deny "git add -A/-u without a path"
	for p in "${paths[@]}"; do
		[[ $p == :/ || $p == : ]] && deny "git add $p"
		[[ ($p == . || $p == ./) && -z ${rp[2]} ]] && deny "git add . at the repo root"
	done
done
exit 0
