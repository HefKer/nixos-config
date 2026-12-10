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
# so a quoted commit message stays one word; heredoc bodies are skipped, so a message read with -F - is never parsed as commands.
segs=()
tokenize() {
	local s=$1 c q='' w='' started=0 seg='' i line d docs=()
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
		'<')
			if [ "${s:i:3}" = '<<<' ]; then
				w+='<<<' started=1
				((i += 2))
			elif [ "${s:i:2}" = '<<' ]; then
				# Heredoc: note its delimiter, quotes dropped, for the newline that starts its body.
				flush
				((i += 2))
				[ "${s:i:1}" = - ] && ((i++))
				while [[ ${s:i:1} == [' '$'\t'] ]]; do ((i++)); done
				line=${s:i}
				line=${line%%[$' \t\n;&|()']*}
				((i += ${#line} - 1))
				line=${line//\'/}
				docs+=("${line//\"/}")
			else
				w+=$c started=1
			fi
			;;
		';' | '&' | '|' | '(' | ')' | $'\n')
			flush
			segs+=("$seg")
			seg=''
			if [ "$c" = $'\n' ]; then
				for d in "${docs[@]}"; do
					while ((i < ${#s})); do
						line=${s:i+1}
						line=${line%%$'\n'*}
						((i += ${#line} + 1))
						while [[ $line == $'\t'* ]]; do line=${line#$'\t'}; done
						[ "$line" = "$d" ] && break
					done
				done
				docs=()
			fi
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
	while [[ ${words[i]} =~ ^[A-Za-z_][A-Za-z0-9_]*= || ${words[i]} == command || ${words[i]} == env || ${words[i]} == sudo ]]; do ((i++)); done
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
					# -u and -S take an optional argument attached, the rest of the cluster.
					[[ $c == [uS] ]] && break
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
	{ read -r git_dir && read -r common_dir && read -r top; } < <(git "${repo[@]}" rev-parse --path-format=absolute --git-dir --git-common-dir --show-toplevel 2>/dev/null) || continue
	[ "$git_dir" = "$common_dir" ] && [ "$(realpath -m "$common_dir")" = "$shared" ] || continue

	if [ "$sub" = commit ]; then
		[ $all = 1 ] && deny "git commit -a"
		continue
	fi
	((all || update)) && [ ${#paths[@]} = 0 ] && deny "git add -A/-u without a path"
	# git runs in -C's directory, else the shell's; a pathspec that names the repo root (., ../, an absolute path) takes everything.
	[ "${repo[0]}" = -C ] && gcwd=${repo[1]} || gcwd=$dir
	for p in "${paths[@]}"; do
		[[ $p == :/ || $p == : ]] && deny "git add $p"
		[[ $p != :* && $(realpath -m "$(resolve "$gcwd" "$p")") == "$(realpath -m "$top")" ]] && deny "git add $p, the repo root"
	done
done
exit 0
