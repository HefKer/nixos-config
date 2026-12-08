"""Append every voxtype transcription to a private per-day log.

Follows the voxtype daemon's journal for its "Transcribed: ..." line, which
holds Whisper's raw text before [text] replacements, and appends each as a
JSON line {"time", "text"} to <state>/voxtype/dictations/<day>.jsonl, mode
0600. The patched daemon logs "Take audio: <path>" just before a take's
"Transcribed:" line; that path becomes the entry's "audio" field. When
[output.post_process] runs, the patched daemon's "Post-processed result:"
line, its answer after replacements, becomes the entry's "cleaned" field,
so an entry is written once its take's next line shows no post-processing
or once the result arrives. Each day
file's mtime is set to its last entry, so a tmpfiles age rule on the
directory prunes by dictation date. The journal cursor is kept beside
the directory, so a restart resumes without gaps or duplicates.

A take voxtype-clean checked or refined has a record in refines.jsonl
whose "output" is the take's post-processed result; the entry gains that
record's REFINE_FIELDS and its "id" as "refine_id", and its "cleaned"
stays the plain cleanup, not the refined text typed in its place.

With agent context on, voxtype-clean leaves each take's lookup (its
length and time taken, never its text) in a runtime file; the entry it
finished within AGENT_WINDOW of gains it as "agent_context".
"""

import datetime
import fcntl
import json
import os
import re
import subprocess
import sys

STATE = os.path.join(
    os.environ.get("XDG_STATE_HOME")
    or os.path.expanduser("~/.local/state"),
    "voxtype",
)
LOG_DIR = os.path.join(STATE, "dictations")
CURSOR = os.path.join(STATE, "dictations.cursor")
REFINES = os.path.join(STATE, "refines.jsonl")
REFINE_FIELDS = ("refined", "guard", "verdict", "model", "prompt", "latency",
                 "rejected")
# A record pairs with an entry logged within this many seconds of it.
REFINE_WINDOW = 120
# Enough of the file's end for the takes of the last REFINE_WINDOW.
REFINE_TAIL = 256 * 1024
AGENT_LOG = os.path.join(
    os.environ.get("XDG_RUNTIME_DIR") or "/tmp", "voxtype-clean",
    "agent-context.json")
# Seconds from a take's transcription to voxtype-clean's end: its
# post_process timeout_ms, plus slack.
AGENT_WINDOW = 15
# On first start, backfill what the journal still holds from the kept window.
BACKFILL = "-30d"

ANSI = re.compile(r"\x1b\[[0-9;]*m")
LINE = re.compile(r"\bINFO\s+Transcribed: (\".*\")\s*$")
AUDIO = re.compile(r"\bINFO\s+Take audio: (\".*\")\s*$")
RESULT = re.compile(r"\bINFO\s+Post-processed result: (\".*\")\s*$")
PROCESSING = "Post-processing, has_context"
# tracing logs the text with Rust's {:?}, a quoted string with these escapes.
ESCAPE = re.compile(r"\\(u\{([0-9a-fA-F]+)\}|.)")
SIMPLE = {"n": "\n", "r": "\r", "t": "\t", "0": "\0"}


def unescape(debug):
    def one(m):
        if m.group(2):
            return chr(int(m.group(2), 16))
        return SIMPLE.get(m.group(1), m.group(1))

    return ESCAPE.sub(one, debug[1:-1])


def parse(message, line=LINE):
    m = line.search(ANSI.sub("", message))
    return unescape(m.group(1)) if m else None


def refine_record(when, cleaned):
    """voxtype-clean's record for the take typed as cleaned, or None."""
    try:
        with open(REFINES, "rb") as f:
            f.seek(max(0, os.path.getsize(REFINES) - REFINE_TAIL))
            lines = f.read().decode("utf-8", "replace").splitlines()
    except OSError:
        return None
    for line in reversed(lines):
        try:
            record = json.loads(line)
            at = datetime.datetime.fromisoformat(record["time"])
        except (ValueError, KeyError, TypeError):
            continue
        if abs((when - at).total_seconds()) > REFINE_WINDOW:
            continue
        if (record.get("output") or "").strip() == cleaned.strip():
            return record
    return None


def agent_record(when):
    """voxtype-clean's agent-context lookup for the take at when, or None."""
    try:
        with open(AGENT_LOG, encoding="utf-8") as f:
            log = json.load(f)
        lag = log.pop("time") - when.timestamp()
    except (OSError, ValueError, KeyError, TypeError, AttributeError):
        return None
    return log if 0 <= lag <= AGENT_WINDOW else None


def append(when, text, audio=None, cleaned=None):
    os.makedirs(LOG_DIR, mode=0o700, exist_ok=True)
    path = os.path.join(LOG_DIR, when.strftime("%Y-%m-%d") + ".jsonl")
    entry = {"time": when.isoformat(timespec="seconds"), "text": text}
    if audio:
        entry["audio"] = audio
    if cleaned is not None:
        entry["cleaned"] = cleaned
        record = refine_record(when, cleaned)
        if record:
            entry["refine_id"] = record["id"]
            entry["cleaned"] = record["cleaned"]
            entry.update((k, record[k]) for k in REFINE_FIELDS if k in record)
    agent = agent_record(when)
    if agent is not None:
        entry["agent_context"] = agent
    line = json.dumps(entry, ensure_ascii=False) + "\n"
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_APPEND, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        # voxtype-clean's reject rewrites day files under this lock.
        fcntl.flock(f, fcntl.LOCK_EX)
        f.write(line)
    stamp = when.timestamp()
    os.utime(path, (stamp, stamp))


def save_cursor(cursor):
    tmp = CURSOR + ".tmp"
    fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as f:
        f.write(cursor)
    os.replace(tmp, CURSOR)


def start_args():
    try:
        with open(CURSOR) as f:
            return ["--after-cursor", f.read().strip()]
    except FileNotFoundError:
        return ["--since", BACKFILL]


def journal(args):
    """Yield each voxtype journal record from journalctl's JSON output."""
    cmd = [
        "journalctl", "--user", "--unit", "voxtype.service",
        "--output", "json", "--all", "--no-pager", *args,
    ]
    out = subprocess.PIPE
    with subprocess.Popen(cmd, stdout=out, encoding="utf-8") as proc:
        for raw in proc.stdout:
            try:
                yield json.loads(raw)
            except ValueError:
                continue
    if proc.returncode:
        raise subprocess.CalledProcessError(proc.returncode, cmd)


# The last "Take audio:" path, waiting for its take's "Transcribed:" line.
pending_audio = None
# The last take's entry, held while its post-processing may log a result.
pending = None


def flush():
    """Write the held entry, if any, and save the cursor past it."""
    global pending
    if pending is None:
        return
    entry, pending = pending, None
    append(entry["when"], entry["text"], entry["audio"], entry.get("cleaned"))
    save_cursor(entry["cursor"])


def record(rec):
    """Log rec if it is a transcription; return whether it was."""
    global pending_audio, pending
    message = rec.get("MESSAGE") or ""
    if isinstance(message, list):  # journald's form for non-UTF-8 bytes
        message = bytes(message).decode("utf-8", "replace")
    audio = parse(message, AUDIO)
    if audio is not None:
        flush()
        pending_audio = audio
        return False
    text = parse(message)
    if text is None:
        if "Transcribed:" in message:
            print("voxtype-log: unparsed line:", message, file=sys.stderr)
            flush()
            pending_audio = None
        elif pending is not None:
            follow_post_processing(rec, message)
        return False
    flush()
    usec = int(rec["__REALTIME_TIMESTAMP"])
    when = datetime.datetime.fromtimestamp(usec / 1e6).astimezone()
    pending = {"when": when, "text": text, "audio": pending_audio,
               "cursor": rec["__CURSOR"], "processing": False}
    pending_audio = None
    return True


def follow_post_processing(rec, message):
    """Hold the pending entry through its post-processing, else write it."""
    if not pending["processing"]:
        if PROCESSING not in message:
            flush()
            return
        pending["processing"] = True
    cleaned = parse(message, RESULT)
    pending["cursor"] = rec["__CURSOR"]
    if cleaned is not None:
        pending["cleaned"] = cleaned
        flush()


def main():
    os.makedirs(STATE, mode=0o700, exist_ok=True)
    # --follow reads only the journal's active files, so catch up without it.
    last = None
    try:
        for rec in journal(start_args()):
            record(rec)
            last = rec["__CURSOR"]
        follow = ["--after-cursor", last] if last else start_args()
    except subprocess.CalledProcessError:
        # A cursor journalctl rejects would fail every restart; go on from now.
        print("voxtype-log: catch-up failed, logging from now",
              file=sys.stderr)
        follow = ["--lines", "0"]
    if last and pending is None:
        save_cursor(last)
    for rec in journal(["--follow"] + follow):
        record(rec)
    # journalctl --follow ends only on error; failing lets systemd restart.
    sys.exit(1)


if __name__ == "__main__":
    main()
