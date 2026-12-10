#!/bin/bash
# PreToolUse Bash hook: rewrites `gh issue view` / `gh pr view` without --json (bare, or
# with --comments) to the issue-tracker doc's Read form; the logic is in
# block-gh-view-comments.py. Reads the hook JSON payload on stdin. Commands that name no
# `gh … view` skip Python.

payload=$(cat)
case "$payload" in
*"gh "*" view"*) ;;
*) exit 0 ;;
esac
printf '%s' "$payload" | exec python3 "$(dirname "$0")/block-gh-view-comments.py"
