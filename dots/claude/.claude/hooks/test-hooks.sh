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
expect $p pass "pgrep -f waybar"
expect $p pass "pkill -x -f waybar"
expect $p pass "echo pkill is a word"
expect $p pass "ls -la"
expect $p pass "git commit -m 'hook: pkill -f / pgrep -f patterns, kill \$(pgrep -f …) too'"
expect $p pass "echo 'pkill -f foo'"
expect $p rewrite "timeout 5 pkill -f foo" "timeout 5 pkill -f '[f]oo'"
expect $p rewrite "for i in 1; do pkill -f foo; done" "for i in 1; do pkill -f '[f]oo'; done"
expect $p pass 'pkill -f "^/nix/store/.*/bin/waybar$"'

g=block-gh-view-comments.sh
expect $g block 'gh issue view 12 --comments --json title,body'
expect $g block 'gh pr view 3 --json body --comments'
expect $g block 'gh issue view 12 --repo hefker/dots-issues --comments'
expect $g block 'gh issue view 12 -c'
expect $g block 'gh pr view --comments | head'
expect $g pass 'gh issue view 12'
expect $g pass 'gh issue view 12 --json title,body,labels,comments'
expect $g pass 'gh issue list --json number'
expect $g pass 'gh issue comment 12 --body "see --comments"'
expect $g pass 'echo gh issue view --comments'

[ $fail -eq 0 ] && echo "hook tests passed"
exit $fail
