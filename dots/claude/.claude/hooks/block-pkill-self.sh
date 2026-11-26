#!/bin/bash
# PreToolUse Bash hook: stops `pkill -f PAT` / `kill $(pgrep -f PAT)` from killing the
# shell running it (exit 144); the logic is in block-pkill-self.py. Reads the hook JSON
# payload on stdin. Commands that name neither tool skip Python.

payload=$(cat)
case "$payload" in
*pkill* | *pgrep*) ;;
*) exit 0 ;;
esac
printf '%s' "$payload" | exec python3 "$(dirname "$0")/block-pkill-self.py"
