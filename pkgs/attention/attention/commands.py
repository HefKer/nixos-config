"""Source: long shell commands that finished unseen, handed over by fish's postexec hook and stored.

An item is keyed to where the command ran: a herdr pane by its terminal id, which survives the
pane moving, or outside herdr the shell's pid and start time, so a reused pid isn't taken for it.
A newer command in the same place replaces the item; a place that's gone drops it.
"""

from pathlib import Path

from . import bands, herdr, store


def session_of(socket_path):
    """herdr.sock sits in ~/.config/herdr for the default session, sessions/<name>/ otherwise."""
    parent = Path(socket_path).parent
    return parent.name if parent.parent.name == "sessions" else "default"


def watched(socket_path, pane_id, snap):
    """herdr's focused pane, in the focused terminal window. Unlike an agent's, a prompt pane over it hides it."""
    return snap.get("focused_pane_id") == pane_id and herdr.agent_notify(str(socket_path), "watching", pane_id).returncode == 0


def started(pid):
    """The process's start time in clock ticks, or None if it's gone."""
    try:
        stat = Path(f"/proc/{pid}/stat").read_text()
    except OSError:
        return None
    return int(stat.rsplit(")", 1)[1].split()[19])


def duration(ms):
    seconds = ms // 1000
    if seconds < 60:
        return f"{seconds}s"
    if seconds < 3600:
        return f"{seconds // 60}m {seconds % 60:02d}s"
    return f"{seconds // 3600}h {seconds // 60 % 60:02d}m"


def short(line, width=40):
    line = " ".join(line.split())
    return line if len(line) <= width else line[: width - 1] + "…"


def item(where, line, status, ms, now):
    """The stored item for a command that finished at `where` (from `place`)."""
    failed = status != 0
    return where | {
        "kind": "command",
        "band": bands.DONE_AGENT,
        "order": now,
        "failed": failed,
        "status": status,
        "title": f"✗ {short(line)} failed ({status})" if failed else f"✓ {short(line)} done",
        "detail": " · ".join(filter(None, [f"ran {duration(ms)}", where.get("place")])),
    }


def in_herdr(socket_path, pane_id):
    """Where a command in this herdr pane ran, and whether the user is watching it; None if herdr doesn't answer."""
    try:
        result = herdr.request(socket_path, "session.snapshot", {})
    except herdr.HerdrError:
        return None
    snap = result.get("snapshot", result)
    pane = next((p for p in snap.get("panes", []) if p["pane_id"] == pane_id), None)
    if pane is None:
        return None
    session = session_of(socket_path)
    workspace = next((w.get("label") for w in snap.get("workspaces", []) if w["workspace_id"] == pane.get("workspace_id")), "")
    tab = next((t.get("label") for t in snap.get("tabs", []) if t["tab_id"] == pane.get("tab_id")), "")
    terminal = pane.get("terminal_id") or pane_id
    where = {
        "id": f"command/{session}/{terminal}",
        "session": session,
        "socket": str(socket_path),
        "terminal_id": terminal,
        "pane_id": pane_id,
        "place": " · ".join(filter(None, [session if session != "default" else "", workspace, tab])),
    }
    return where, watched(socket_path, pane_id, snap)


def in_terminal(pid):
    """Where a command in a shell outside herdr ran, and whether its terminal is in view; None if no window holds it."""
    code = herdr.agent_notify("", "shown", str(pid)).returncode
    if code not in (0, 1):
        return None
    where = {"id": f"command/shell/{pid}", "pid": pid, "started": started(pid), "place": "terminal"}
    return where, code == 0


def finished(line, status, ms, pid, env, now):
    """Stores a long command that ended unseen, replacing its place's earlier item. Returns the item, or None."""
    found = None
    if env.get("HERDR_PANE_ID") and env.get("HERDR_SOCKET_PATH"):
        found = in_herdr(env["HERDR_SOCKET_PATH"], env["HERDR_PANE_ID"])
    if found is None:
        found = in_terminal(pid)
    if found is None or found[1]:
        return None
    new = item(found[0], line, status, ms, now)
    with store.locked() as state:
        state.commands[new["id"]] = new
    return new


def current_pane(record, snaps):
    """The pane a herdr item's terminal sits in now, as (pane id, snapshot), or None."""
    snap = snaps.get(record["session"], (None, {}))[1]
    pane = next((p for p in snap.get("panes", []) if (p.get("terminal_id") or p["pane_id"]) == record["terminal_id"]), None)
    return (pane["pane_id"], snap) if pane else None


def prune(records, snaps, unreachable, started=started):
    """Drops items whose pane closed or whose shell exited, and follows moved panes.
    A herdr session that didn't answer keeps its items, since a slow reply isn't a closed pane."""
    for key, record in list(records.items()):
        if "pid" in record:
            if started(record["pid"]) != record["started"]:
                del records[key]
        elif record["session"] not in unreachable:
            found = current_pane(record, snaps)
            if found is None:
                del records[key]
            else:
                record["pane_id"] = found[0]


def items(state):
    return list(state.commands.values())


def seen(record, snaps):
    """Whether the user is looking at the item's pane or terminal now, which handles it."""
    if "pid" in record:
        return herdr.agent_notify("", "shown", str(record["pid"])).returncode == 0
    found = current_pane(record, snaps)
    return bool(found) and watched(record["socket"], *found)


def go(item):
    """Going to a command item handles it once its pane is focused, or its terminal raised."""
    if "pid" in item:
        herdr.agent_notify("", "raise", str(item["pid"]))
    else:
        done = herdr.agent_notify(item["socket"], "focus", item["pane_id"])
        if done.returncode:
            raise herdr.HerdrError(done.stderr.strip() or f"agent-notify focus exited {done.returncode}")
    with store.locked() as state:
        state.commands.pop(item["id"], None)
