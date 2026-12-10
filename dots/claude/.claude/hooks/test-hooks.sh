#!/bin/bash
# Tests for the PreToolUse Bash hooks here: feeds each a sample payload on stdin and
# checks the outcome (pass, rewrite, block). Kills nothing. Run: bash test-hooks.sh
cd "$(dirname "$0")" || exit 1
fail=0

# expect HOOK OUTCOME COMMAND [EXPECTED_REWRITE]
# OUTCOME: pass (exit 0, no output), rewrite (exit 0, updatedInput), block (exit 2)
expect() {
	local hook=$1 want=$2 cmd=$3 rewrite=$4 out code got
	out=$(jq -n --arg c "$cmd" '{tool_name:"Bash",tool_input:{command:$c,description:"d"}}' | bash "$hook" 2>&1)
	code=$?
	if [ $code -eq 2 ]; then
		got=block
	elif [ $code -eq 0 ] && [ -z "$out" ]; then
		got=pass
	elif [ $code -eq 0 ] && jq -e '.hookSpecificOutput.updatedInput.command' <<<"$out" >/dev/null 2>&1; then
		got=rewrite
		if [ "$(jq -r .hookSpecificOutput.updatedInput.description <<<"$out")" != d ]; then
			got="rewrite dropping other input fields"
		elif [ -n "$rewrite" ]; then
			local new
			new=$(jq -r .hookSpecificOutput.updatedInput.command <<<"$out")
			[ "$new" = "$rewrite" ] || got="rewrite to: $new"
		fi
	else
		got="exit $code: $out"
	fi
	if [ "$got" != "$want" ]; then
		printf '✗ %s: %s\n  want %s, got %s\n' "$hook" "$cmd" "$want" "$got"
		fail=1
	fi
}

p=block-pkill-self.sh
# Self-kills seen in real sessions.
expect $p rewrite 'pkill -f "nvim -S probe7.lua"' 'pkill -f "[n]vim -S probe7.lua"'
expect $p block "pkill -f '[v]esktop'; sleep 1; vesktop --enable-logging &"
expect $p rewrite "pkill -f 'input-test'" "pkill -f '[i]nput-test'"
expect $p rewrite 'kill $(pgrep -f qute-sandbox)' "kill \$(pgrep -f '[q]ute-sandbox')"
expect $p block "pkill -f '[p]roxy-why'; ~/nixos/dots/scripts/proxy-why example.com"
expect $p rewrite "pkill -f input-test" "pkill -f '[i]nput-test'"
expect $p rewrite "sudo pkill -9 -f 'foo bar'" "sudo pkill -9 -f '[f]oo bar'"
expect $p rewrite "pkill --signal TERM --full foo" "pkill --signal TERM --full '[f]oo'"
expect $p rewrite "pgrep -f foo | xargs kill" "pgrep -f '[f]oo' | xargs kill"
# A bracket elsewhere in the command no longer hides the pattern.
expect $p rewrite "jq '.[]' x.json; pkill -f waybar" "jq '.[]' x.json; pkill -f '[w]aybar'"
expect $p rewrite '[[ -e x ]] && pkill -f waybar' "[[ -e x ]] && pkill -f '[w]aybar'"
# Patterns that can't be bracketed safely: block.
expect $p block 'pkill -f "$name"'
expect $p block "pkill -f '.*waybar'"
# Safe already: pass.
expect $p pass "pkill -f '[v]esktop'"
expect $p pass "pkill waybar"
expect $p rewrite "pgrep -f waybar" "pgrep -f '[w]aybar'"
expect $p rewrite 'until ! pgrep -f "scripts/same-system"; do sleep 5; done' 'until ! pgrep -f "[s]cripts/same-system"; do sleep 5; done'
expect $p pass "pkill -x -f waybar"
expect $p pass "echo pkill is a word"
expect $p pass "ls -la"
expect $p pass "git commit -m 'hook: pkill -f / pgrep -f patterns, kill \$(pgrep -f …) too'"
expect $p pass "echo 'pkill -f foo'"
expect $p rewrite "timeout 5 pkill -f foo" "timeout 5 pkill -f '[f]oo'"
expect $p rewrite "for i in 1; do pkill -f foo; done" "for i in 1; do pkill -f '[f]oo'; done"
expect $p pass 'pkill -f "^/nix/store/.*/bin/waybar$"'

g=block-gh-view-comments.sh
# The issue Read form, as docs/agents/issue-tracker.md gives it (checked against the doc below).
ij="--json title,body,labels,comments --jq '.title, ([.labels[].name] | join(\", \")), .body, (.comments[].body)'"
pj="--json title,body,labels,comments,reviews --jq '.title, ([.labels[].name] | join(\", \")), .body, (.comments[].body), (.reviews[].body | select(. != \"\"))'"
doc=../../../../docs/agents/issue-tracker.md
if [ -f "$doc" ]; then
	read_cmd=$(grep -oE '^- \*\*Read\*\*: `[^`]*`' "$doc" | sed -E 's/^[^`]*`//; s/`$//')
	expect $g rewrite 'gh issue view 12 --repo HefKer/nixos-issues --comments' "${read_cmd/<n>/12}"
	# implement-ticket step 1 carries the same command literally.
	grep -qF "\`$read_cmd\`" ../../../../.claude/skills/implement-ticket/SKILL.md || {
		echo "✗ implement-ticket step 1 no longer holds the doc's Read command"
		fail=1
	}
fi
# --comments or no --json: rewritten to the Read form, other flags kept.
expect $g rewrite 'gh issue view 12 --repo HefKer/nixos-issues --comments' "gh issue view 12 --repo HefKer/nixos-issues $ij"
expect $g rewrite 'gh issue view 12 --repo HefKer/nixos-issues' "gh issue view 12 --repo HefKer/nixos-issues $ij"
expect $g rewrite 'gh issue view 12 -c' "gh issue view 12 $ij"
expect $g rewrite 'gh pr view 3 --comments' "gh pr view 3 $pj"
expect $g rewrite 'gh pr view' "gh pr view $pj"
expect $g rewrite 'cat docs/agents/issue-tracker.md; gh issue view 12 --comments --repo o/r && echo ok' "cat docs/agents/issue-tracker.md; gh issue view 12 --repo o/r $ij && echo ok"
expect $g rewrite 'gh issue view 1 -c; gh issue view 2' "gh issue view 1 $ij; gh issue view 2 $ij"
expect $g rewrite '(cd x && gh issue view 12 )' "(cd x && gh issue view 12 $ij )"
# A redirection stays after the rewritten words.
expect $g rewrite 'gh issue view 12 --comments > ~/out.txt 2>&1' "gh issue view 12 $ij > ~/out.txt 2>&1"
expect $g rewrite 'gh issue view 12 2>/dev/null; echo' "gh issue view 12 $ij 2>/dev/null; echo"
# --json with --comments: gh rejects it; blocked.
expect $g block 'gh issue view 12 --comments --json title,body'
expect $g block 'gh pr view 3 --json body --comments'
# --comments where a rewrite isn't safe: blocked.
expect $g block 'gh pr view --comments | head'
expect $g block 'x=$(gh issue view 12 --comments)'
expect $g block 'gh issue view "$n" --comments'
expect $g block 'gh issue view 12 --comments --web'
expect $g block 'gh issue view 12 -wc'
expect $g block 'gh issue view 12 --comments 2>&1 | head'
# Bare where a rewrite isn't safe, or --json already: unchanged.
expect $g pass 'gh issue view 12 | head'
expect $g pass 'gh issue view 12 --web'
expect $g pass 'gh issue view "$n"'
expect $g pass 'gh issue view 12 --json title,body,labels,comments'
expect $g pass "gh issue view 12 $ij"
expect $g pass 'git commit -m "x; gh issue view 12"'
expect $g pass 'gh issue list --json number'
expect $g pass 'gh issue comment 12 --body "see --comments"'
expect $g pass 'echo gh issue view --comments'

a=block-amend-merge.sh
# Run from pre-commit, git exports GIT_DIR and GIT_INDEX_FILE, which would aim every git call below at the repo being committed to and recurse through its hook.
# shellcheck disable=SC2046
unset $(git rev-parse --local-env-vars)
# Two throwaway repos: HEAD a merge in one, a plain commit in the other.
amend_tmp=$(mktemp -d)
(
	export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_NOSYSTEM=1 GIT_AUTHOR_NAME=t GIT_AUTHOR_EMAIL=t@t GIT_COMMITTER_NAME=t GIT_COMMITTER_EMAIL=t@t
	gt() { git -C "$amend_tmp/$1" -c core.hooksPath=/dev/null "${@:2}"; }
	for r in merge plain; do git init -q -b main "$amend_tmp/$r" && gt $r commit -q --allow-empty -m base; done
	gt merge checkout -q -b side && gt merge commit -q --allow-empty -m side
	gt merge checkout -q main && gt merge commit -q --allow-empty -m main
	gt merge merge -q --no-ff --no-edit side
)
m=$amend_tmp/merge
n=$amend_tmp/plain
expect $a block "git -C $m commit --amend"
expect $a block "git -C $m commit --amend --no-edit"
expect $a block "git -C $m -c core.hooksPath=x commit -a --amend -m 'x'"
expect $a block "cd $m && git commit --amend"
expect $a block "(cd $m && git add -A && git commit --amend --no-edit)"
expect $a block "git -C $m commit -m 'a; b' --amend"
expect $a block "GIT_EDITOR=true git -C $m commit --amend"
expect $a block "env git -C $m commit --amend"
expect $a block "git --git-dir=$m/.git commit --amend"
expect $a pass "git -C $n commit --amend"
expect $a pass "git --git-dir=$n/.git commit --amend"
expect $a pass "cd $n && git commit --amend --no-edit"
expect $a pass "git -C $m commit -m 'fix'"
expect $a pass "git -C $m log --amend"
expect $a pass "echo git -C $m commit --amend"
rm -rf "$amend_tmp"

s=block-commit-all.sh
# shellcheck disable=SC2046
unset $(git rev-parse --local-env-vars)
# A throwaway main checkout as the shared one, its linked worktree, and another repo; never the real repo's worktree list.
sweep_tmp=$(mktemp -d)
(
	export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_NOSYSTEM=1 GIT_AUTHOR_NAME=t GIT_AUTHOR_EMAIL=t@t GIT_COMMITTER_NAME=t GIT_COMMITTER_EMAIL=t@t
	for r in main other; do
		git init -q -b main "$sweep_tmp/$r" && git -C "$sweep_tmp/$r" -c core.hooksPath=/dev/null commit -q --allow-empty -m base
	done
	mkdir "$sweep_tmp/main/sub"
	git -C "$sweep_tmp/main" -c core.hooksPath=/dev/null worktree add -q -b wt "$sweep_tmp/wt"
)
m=$sweep_tmp/main
w=$sweep_tmp/wt
o=$sweep_tmp/other
export CLAUDE_SHARED_CHECKOUT=$m
expect $s block "git -C $m commit -am x"
expect $s block "git -C $m commit -a -m x"
expect $s block "git -C $m commit --all -m x"
expect $s block "git -C $m commit -qam x"
expect $s block "cd $m && git add -A && git commit -m x"
expect $s block "git -C $m add --all"
expect $s block "git -C $m add -u"
expect $s block "git -C $m add ."
expect $s block "git -C $m add -A ."
expect $s block "git -C $m/sub add :/"
expect $s block "git -C $m commit -m 'a; b' -a"
expect $s block "git --git-dir=$m/.git commit -am x"
expect $s pass "git -C $w commit -am x"
expect $s pass "cd $w && git add -A"
expect $s pass "git -C $w add ."
expect $s pass "git -C $o add -A"
expect $s pass "git -C $m commit -m x -- path"
expect $s pass "git -C $m commit -m x path"
expect $s pass "git -C $m add path"
expect $s pass "git -C $m add -A path"
expect $s pass "git -C $m/sub add ."
expect $s pass "git -C $m commit -m 'fix -a flag and --all, then -am' -- path"
expect $s pass "git -C $m commit -m \"see git add -A\" path"
expect $s pass "git -C $m commit -ma path"
expect $s pass "git -C $m log --all"
expect $s pass "echo git -C $m commit -am x"
# Any pathspec naming the root, however spelled.
expect $s block "git -C $m/sub add ../"
expect $s block "git -C $m add sub/.."
expect $s block "git -C $m add -A $m"
expect $s block "sudo git -C $m add -A"
# A heredoc body is message text, not commands; the command after it still counts.
expect $s pass "git -C $m commit -F - -- path <<'EOF'
don't run git add -A here
EOF"
expect $s block "git -C $m commit -F - -- path <<-EOF
	text
	EOF
git -C $m add -A"
# -u and -S take an attached argument: the a in it is no -a.
expect $s pass "git -C $m commit -uall -m x -- path"
expect $s pass "git -C $m commit -Sabc -m x -- path"
unset CLAUDE_SHARED_CHECKOUT
rm -rf "$sweep_tmp"

[ $fail -eq 0 ] && echo "hook tests passed"
exit $fail
