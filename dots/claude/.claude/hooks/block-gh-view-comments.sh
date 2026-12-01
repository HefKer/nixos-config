#!/bin/bash
# PreToolUse Bash hook: rejects `gh issue view` / `gh pr view` with --comments.
# With --json, gh errors "specify only one of --comments or --json". Without it, off a
# TTY gh prints nothing for an issue with no comments and drops the body when piped.
# Reads the hook JSON payload on stdin.

payload=$(cat)
case "$payload" in
*"gh "*" view"*) ;;
*) exit 0 ;;
esac
cmd=$(jq -r '.tool_input.command // empty' <<<"$payload" 2>/dev/null)

# Each `gh issue|pr view …` invocation, up to the next command separator.
views=$(grep -oE '(^|[;&|(`]|\$\()[[:space:]]*gh[[:space:]]+(issue|pr)[[:space:]]+view\b[^;&|)`]*' <<<"$cmd")
[ -z "$views" ] && exit 0

while IFS= read -r v; do
	grep -qE '[[:space:]](--comments|-c)\b' <<<"$v" || continue
	kind=$(grep -oE '\b(issue|pr)\b' <<<"$v" | head -1)
	if [ "$kind" = pr ]; then
		fields=title,body,state,author,files,reviews,comments
	else
		fields=title,body,labels,comments
	fi
	if grep -qE '[[:space:]]--json\b' <<<"$v"; then
		why="gh rejects --comments together with --json (\"specify only one of --comments or --json\")."
	else
		why="without a TTY, --comments prints nothing for a $kind with no comments and drops the body when piped."
	fi
	echo "Blocked: $why Use: gh $kind view <n> --json $fields (add --jq to shape it; keep --repo if you had it)." >&2
	exit 2
done <<<"$views"
exit 0
