#!/usr/bin/env python3
"""PreToolUse Bash hook: turns `gh issue view` / `gh pr view` without --json into the
issue-tracker doc's Read form, which prints title, labels, body and comments.

Off a TTY, --comments prints only the comments (nothing for an issue with none) and a
bare view can print an empty body; with --json, --comments is an error ("specify only
one of --comments or --json"). Each such view is rewritten to
`gh <kind> view <args without --comments> --json FIELDS --jq 'JQ'` and returned as
updatedInput. Where the rewrite isn't safe (the output feeds a pipe or a $(), an
argument the hook can't parse, a heredoc in the command, --web/--jq/--template), a view
with --comments is blocked with the Read form to use and a bare view passes unchanged.

Reads the hook payload on stdin. Exit 0 with no output: allowed unchanged.
Exit 0 with JSON: rewritten. Exit 2 with stderr: blocked.
"""

import json
import re
import sys

# The Read form per kind: --json fields and --jq filter. The issue form is the one in
# docs/agents/issue-tracker.md; test-hooks.sh checks the two match.
FORMS = {
    "issue": (
        "title,body,labels,comments",
        '.title, ([.labels[].name] | join(", ")), .body, (.comments[].body)',
    ),
    "pr": (
        "title,body,labels,comments,reviews",
        '.title, ([.labels[].name] | join(", ")), .body, (.comments[].body),'
        ' (.reviews[].body | select(. != ""))',
    ),
}
# A `gh issue|pr view` invocation: its opener, then its argument text up to the next
# command separator.
VIEW = re.compile(
    r"(?P<open>^|[;&|(`\n]|\$\()[ \t]*(?P<gh>gh[ \t]+(?P<kind>issue|pr)[ \t]+view)"
    r"(?![\w-])(?P<args>[^;&|)`\n]*)"
)
# A word with nothing the shell expands or quotes, so it can be re-emitted as is.
BARE = re.compile(r"[A-Za-z0-9_./:=,@%+-]+")
COMMENTS = {"--comments", "-c"}
SHORT_C = re.compile(r"-[a-zA-Z]*c[a-zA-Z]*")
REDIRECT = re.compile(r"(?=(?:^|(?<=[ \t]))\d*[<>])")
PIPE_AFTER = re.compile(r"(?:&-?\d*[^;&|\n]*)*[ \t]*\|(?!\|)")
# Flags that shape output themselves; a rewrite would fight them.
OWN_OUTPUT = re.compile(r"--(web|jq|template)(=|$)|-[wqt]$")


def quote_at(text, pos):
    """The quote (' or ") open at pos, or "" outside quotes. Ignores nesting in $()."""
    quote, i = "", 0
    while i < pos:
        c = text[i]
        if c == "\\" and quote != "'":
            i += 2
            continue
        if c == quote:
            quote = ""
        elif not quote and c in "'\"":
            quote = c
        i += 1
    return quote


def read_form(kind, args):
    fields, jq = FORMS[kind]
    return " ".join([f"gh {kind} view", *args, "--json", fields, "--jq", f"'{jq}'"])


def block(msg):
    print(f"Blocked by block-gh-view-comments: {msg}", file=sys.stderr)
    sys.exit(2)


def main():
    try:
        payload = json.load(sys.stdin)
    except ValueError:
        return
    tool_input = payload.get("tool_input") or {}
    cmd = tool_input.get("command") or ""

    edits = []  # (start, end, replacement)
    for m in VIEW.finditer(cmd):
        if quote_at(cmd, m.start("gh")):
            continue  # a word in an argument, such as a commit message
        # A trailing redirection (`> f`, `2>&1`) stays after the rewritten words.
        args = REDIRECT.split(m.group("args"), 1)[0]
        kind, words = m.group("kind"), args.split()
        # --comments=… or -c inside a cluster of short flags: comments, but not dropped
        # by removing a word.
        tangled = any(
            w.startswith("--comments=") or SHORT_C.fullmatch(w) and w != "-c" for w in words
        )
        comments = tangled or any(w in COMMENTS for w in words)
        if any(w == "--json" or w.startswith("--json=") for w in words):
            if comments:
                block(
                    'gh rejects --comments together with --json ("specify only one of '
                    f"--comments or --json\"). Drop --comments and add comments to --json, e.g.: "
                    + read_form(kind, ["<n>", "--repo", "<repo>"])
                )
            continue
        args_end = m.start("args") + len(args.rstrip())
        # A pipe after the view, past any `&1` / `&> f` the separator class cut off.
        piped = PIPE_AFTER.match(cmd, m.end("args"))
        safe = (
            all(BARE.fullmatch(w) for w in words)
            and not any(OWN_OUTPUT.match(w) for w in words)
            and not tangled
            and m.group("open") not in ("`", "$(")
            and not piped
            and "<<" not in cmd
        )
        if not safe:
            if comments:
                block(
                    f"off a TTY, --comments prints only the comments (nothing for one "
                    "with none) and drops the body, and this call can't be rewritten safely "
                    "(a pipe, a $(), quoting, a heredoc or --web/--jq/--template). Use: "
                    + read_form(kind, ["<n>", "--repo", "<repo>"])
                    + " (keep your other flags)."
                )
            continue
        kept = [w for w in words if w not in COMMENTS]
        edits.append((m.start("gh"), args_end, read_form(kind, kept)))

    if not edits:
        return
    new = cmd
    for start, end, text in reversed(edits):
        new = new[:start] + text + new[end:]
    print(json.dumps({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "updatedInput": {**tool_input, "command": new},
            "additionalContext": (
                "block-gh-view-comments rewrote gh issue/pr view to the issue-tracker "
                "doc's Read form, since --comments or a view without --json drops the "
                "body off a TTY; it ran as: " + new
            ),
        }
    }))


if __name__ == "__main__":
    main()
