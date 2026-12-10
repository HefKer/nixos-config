#!/usr/bin/env python3
"""PreToolUse Bash hook: keeps pkill/pgrep -f patterns (`pkill -f PAT`, `kill $(pgrep -f PAT)`,
`until ! pgrep -f PAT` wait loops) from killing or hanging
the shell that runs them.

The shell's own command line holds the whole command, so PAT matches it whenever PAT,
as a regex, matches the command text; pkill then kills its own shell (exit 144).
For each such pattern the hook brackets its first character ('[v]esktop' no longer
matches the text '[v]esktop') and returns the rewrite as updatedInput. When the
rewrite still self-matches (the plain word appears elsewhere in the command) or the
pattern can't be rewritten safely, it blocks with the reason.

Reads the hook payload on stdin. Exit 0 with no output: allowed unchanged.
Exit 0 with JSON: rewritten. Exit 2 with stderr: blocked.
"""

import json
import re
import subprocess
import sys

# Ends a simple command outside quotes.
TERMINATORS = set(";&|()\n`")
# Options of pkill/pgrep that take a separate argument.
ARG_OPTS = set("dgGPstuUFq") | {
    "--delimiter", "--pgroup", "--group", "--parent", "--session", "--terminal",
    "--euid", "--uid", "--pidfile", "--signal", "--ns", "--nslist", "--queue",
    "--older", "--newer", "--cgroup", "--env",
}
SIGNALS = re.compile(r"-(\d+|[A-Z][A-Z0-9+-]*)$")
# A first character that is a plain literal both in the regex and in the shell.
SAFE_FIRST = re.compile(r"[A-Za-z0-9_/@%:=,]")
# A $ that starts a parameter, command or arithmetic expansion.
EXPANSION = re.compile(r"\$[A-Za-z_0-9{(@*#?$!-]")
# A bare word with nothing the shell expands, so it can be single-quoted whole.
BARE = re.compile(r"[A-Za-z0-9_./:=,@%+-]+")
TOOL = re.compile(r"(?<![\w.-])(pkill|pgrep)(?![\w.-])")
# What may come right before a command word: a separator, a keyword, or a wrapper such
# as sudo, timeout 5, env X=1. Words inside quotes (a commit message) don't count.
COMMAND_START = re.compile(
    r"(?:^|[;&|(`{!\n]|\$\(|\b(?:then|do|else|exec|command|nice|nohup|xargs)"
    r"|\bsudo(?:\s+-\S+)*|\btimeout(?:\s+-\S+)*\s+\S+|\benv(?:\s+\S+=\S*)*)\s*$"
)
SUBST = re.compile(r"(\$\(|`)\s*$")
REMEDY = (
    " To find the PID: `pgrep -af X | grep -v pgrep`, then `kill <pid>` "
    "(a wait loop: poll that PID, not `pgrep -f`)."
)


def tokens(text, pos):
    """Shell words from pos up to the next unquoted terminator.

    Yields (value, start, end, quoting, dynamic): quoting is the first char's context,
    "'" or '"' when the word opens with that quote, "" when bare, None when it comes
    from an escape or expansion; dynamic is true when a $ or ` expansion makes the
    value unknowable here.
    """
    out = []
    i, n = pos, len(text)
    while i < n:
        c = text[i]
        if c in " \t":
            i += 1
            continue
        if c in TERMINATORS:
            break
        start, val, first, dynamic = i, [], None, False
        while i < n and text[i] not in " \t" and text[i] not in TERMINATORS:
            c = text[i]
            here = None
            if c == "'":
                j = text.find("'", i + 1)
                if j < 0:
                    return out, False
                chunk, here = text[i + 1 : j], "'"
                i = j + 1
            elif c == '"':
                j, chunk, ok = i + 1, [], False
                while j < n:
                    if text[j] == "\\" and j + 1 < n:
                        chunk.append(text[j + 1])
                        j += 2
                    elif text[j] == '"':
                        ok = True
                        break
                    else:
                        dynamic |= text[j] == "`" or bool(EXPANSION.match(text, j))
                        chunk.append(text[j])
                        j += 1
                if not ok:
                    return out, False
                chunk, here = "".join(chunk), '"'
                i = j + 1
            elif c == "\\" and i + 1 < n:
                chunk, here = text[i + 1], None
                i += 2
            else:
                chunk, here = c, ("" if c not in "$*?[{~" else None)
                dynamic |= bool(EXPANSION.match(text, i - 1))
                i += 1
            if first is None and not val and chunk:
                first = here
            if chunk:
                val.append(chunk)
        out.append(("".join(val), start, i, first, dynamic))
    return out, True


def pattern_of(words):
    """The -f pattern word of a pkill/pgrep invocation, plus whether -i and -x apply."""
    full = ignore = exact = False
    pat = None
    k = 0
    while k < len(words):
        w = words[k][0]
        if w == "--":
            k += 1
            if k < len(words):
                pat = words[k]
            break
        if w.startswith("--"):
            name = w.split("=", 1)[0]
            full |= name == "--full"
            ignore |= name == "--ignore-case"
            exact |= name == "--exact"
            if name in ARG_OPTS and "=" not in w:
                k += 1
        elif w.startswith("-") and len(w) > 1:
            if SIGNALS.match(w):
                pass
            else:
                for m, ch in enumerate(w[1:]):
                    full |= ch == "f"
                    ignore |= ch == "i"
                    exact |= ch == "x"
                    if ch in ARG_OPTS:
                        if m == len(w) - 2:
                            k += 1
                        break
        else:
            pat = words[k]
            break
        k += 1
    return (pat if full else None), ignore, exact


def matches(regex, text, ignore, exact):
    """Whether pgrep's ERE matches text, by grep -E with the text as one record."""
    if exact:
        regex = f"^({regex})$"
    args = ["grep", "-zqE"] + (["-i"] if ignore else []) + ["-e", regex]
    r = subprocess.run(args, input=text.encode(), capture_output=True)
    return r.returncode == 0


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


def finds(cmd):
    """(tool, pattern word, ignore, exact) for each -f pattern that can kill the shell."""
    found = []
    for m in TOOL.finditer(cmd):
        start = COMMAND_START.search(cmd, 0, m.start())
        quote = quote_at(cmd, m.start())
        if not start or quote == "'" or quote == '"' and not SUBST.search(start.group()):
            continue  # a word in an argument, such as a commit message
        words, ok = tokens(cmd, m.end())
        if not ok:
            continue
        pat, ignore, exact = pattern_of(words)
        if pat is not None:
            found.append((m.group(1), pat, ignore, exact))
    return found


def bracket(cmd, word):
    """cmd with the word's first pattern character bracketed, or None if unsafe."""
    val, start, end, quoting, dynamic = word
    if dynamic or quoting is None or not val or not SAFE_FIRST.match(val[0]):
        return None
    if quoting == "":
        if BARE.fullmatch(cmd[start:end]):
            return cmd[:start] + f"'[{val[0]}]{val[1:]}'" + cmd[end:]
        return cmd[:start] + f"'[{val[0]}]'" + cmd[start + 1 :]
    if cmd[start + 1] != val[0]:
        return None
    return cmd[: start + 1] + f"[{val[0]}]" + cmd[start + 2 :]


def block(msg):
    print(f"Blocked by block-pkill-self: {msg}", file=sys.stderr)
    sys.exit(2)


def main():
    try:
        payload = json.load(sys.stdin)
    except ValueError:
        return
    tool_input = payload.get("tool_input") or {}
    cmd = tool_input.get("command") or ""
    for tool, word, _, _ in finds(cmd):
        if word[4]:
            block(
                f"`{tool} -f {cmd[word[1]:word[2]]}` takes its pattern from an expansion, so "
                "this hook can't tell whether it matches this command's own text (then the "
                "shell running it is killed, exit 144). Write the pattern out with its first "
                "character bracketed, e.g. '[v]esktop', or kill a recorded PID." + REMEDY
            )
    hits = [h for h in finds(cmd) if matches(h[1][0], cmd, h[2], h[3])]
    if not hits:
        return

    new = cmd
    for tool, word, _, _ in sorted(hits, key=lambda h: h[1][1], reverse=True):
        if word[0].startswith("["):
            continue  # already bracketed; the check below says why it still matches
        rewritten = bracket(new, word)
        if rewritten is None:
            block(
                f"`{tool} -f {word[0]}` would kill this shell: the pattern, as a regex, "
                "matches this command's own text, and the shell's command line holds that "
                f"text. Its first character can't be bracketed safely here; write it as "
                f"'[x]rest' (e.g. '[v]esktop'), or kill a recorded PID." + REMEDY
            )
        new = rewritten

    still = [h for h in finds(new) if matches(h[1][0], new, h[2], h[3])]
    if still:
        tool, word, _, _ = still[0]
        block(
            f"`{tool} -f {word[0]}` would kill this shell (exit 144): the pattern, as a "
            "regex, still matches other text in this same command (the plain word appears "
            "elsewhere, e.g. the program being restarted), so bracketing a character "
            f"doesn't help. Run the {tool} as its own Bash call, or kill a recorded PID." + REMEDY
        )

    print(json.dumps({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "updatedInput": {**tool_input, "command": new},
            "additionalContext": (
                "block-pkill-self rewrote the command so its pkill/pgrep -f pattern can't "
                "match the shell running it (that would kill the shell, exit 144); it ran as: "
                + new
            ),
        }
    }))


if __name__ == "__main__":
    main()
