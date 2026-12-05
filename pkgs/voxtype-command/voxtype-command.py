"""Spoken commands: a voxtype take whose text runs a mapped shell command instead of being typed.

Run with no arguments from a niri bind, it toggles a command take. Idle, it starts one through
voxtype-dictate (which refuses while the mic is muted) with the transcript sent to a file, so
nothing is typed. Recording, it stops the take, waits for the transcript, and runs the command
whose phrase matches it, or toasts "No command: <text>".

The phrase -> command map is $XDG_CONFIG_HOME/voxtype/commands.toml, read on every take.
"""

import json
import os
import subprocess
import sys
import tomllib


def normalize(text):
    """Lowercase, letters and digits only: "Meme save." and "meme-save" both become "memesave"."""
    return "".join(c for c in text.lower() if c.isalnum())


def tolerance(phrase):
    """Edits allowed against a normalized phrase: one per four letters, so a short phrase must match exactly."""
    return len(phrase) // 4


def distance(a, b):
    """Levenshtein distance."""
    previous = list(range(len(b) + 1))
    for i, ca in enumerate(a, 1):
        current = [i]
        for j, cb in enumerate(b, 1):
            current.append(min(previous[j] + 1, current[j - 1] + 1, previous[j - 1] + (ca != cb)))
        previous = current
    return previous[-1]


def match(text, commands):
    """The command whose phrase is uniquely closest to text within its tolerance, else None."""
    heard = normalize(text)
    if not heard:
        return None
    scored = {}
    for phrase, command in commands.items():
        key = normalize(phrase)
        d = distance(heard, key)
        if key and d <= tolerance(key):
            scored.setdefault(d, set()).add(command)
    if not scored:
        return None
    best = scored[min(scored)]
    return next(iter(best)) if len(best) == 1 else None


def load_commands(path):
    with open(path, "rb") as f:
        table = tomllib.load(f)
    return {phrase: command for phrase, command in table.items() if isinstance(command, str)}


def toast(title):
    # Its own category: voxtype-toast dismisses the "voxtype" one as the take goes idle.
    subprocess.run(["dms", "ipc", "call", "toast", "warnWith", title, "", "", "voxtype-command"],
                   stdout=subprocess.DEVNULL, check=False)


def stop_and_dispatch(commands_path):
    # --wait with no --wait-file follows the take's own --file; a take without one (a Mod+' dictation) makes it fail before signalling, printing nothing.
    waited = subprocess.run(["voxtype", "record", "stop", "--wait", "--json"],
                            stdout=subprocess.PIPE, text=True, check=False)
    if waited.returncode == 1 and not waited.stdout.strip():
        os.execvp("voxtype", ["voxtype", "record", "stop"])
    outcome = json.loads(waited.stdout)
    if outcome.get("status") == "empty":
        toast("No command: nothing heard")
        return
    if outcome.get("status") != "ok":
        toast(f"No command: {outcome.get('message') or outcome.get('status')}")
        return
    text = outcome.get("text", "").strip()
    try:
        commands = load_commands(commands_path)
    except (OSError, tomllib.TOMLDecodeError) as e:
        toast(f"No command: {commands_path} unreadable ({e})")
        return
    command = match(text, commands)
    if command is None:
        toast(f"No command: {text}")
        return
    os.execvp("bash", ["bash", "-c", command])


def main():
    runtime = os.environ.get("XDG_RUNTIME_DIR") or f"/run/user/{os.getuid()}"
    config = os.environ.get("XDG_CONFIG_HOME") or os.path.expanduser("~/.config")
    state = subprocess.run(["voxtype", "status"], stdout=subprocess.PIPE, text=True,
                           check=False).stdout.strip()
    if state == "idle":
        take = os.path.join(runtime, "voxtype-command", "take.txt")
        os.execvp("voxtype-dictate", ["voxtype-dictate", f"--file={take}"])
    elif state == "recording":
        stop_and_dispatch(os.path.join(config, "voxtype", "commands.toml"))
    # Transcribing: a --file override written now would capture that take's text instead; streaming (Parakeet) consumes --file at start, so --wait can't follow it.


if __name__ == "__main__":
    sys.exit(main())
