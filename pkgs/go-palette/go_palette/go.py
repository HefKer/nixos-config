"""Going to a destination: focused if it is already open, opened if not."""

import json
import os
import subprocess
import time
from pathlib import Path

from . import sources

QUTE = "org.qutebrowser.qutebrowser"


class Fail(Exception):
    pass


def run(*argv, env=None, check=True):
    done = subprocess.run(argv, capture_output=True, text=True, env=env, check=False)
    if check and done.returncode != 0:
        raise Fail(f"{argv[0]} {argv[1] if len(argv) > 1 else ''} failed: {done.stderr.strip()[:200]}")
    return done.stdout


def spawn(*argv):
    """Detached from the shell, as niri's binds spawn."""
    run("niri", "msg", "action", "spawn", "--", *argv)


def niri_windows():
    return json.loads(run("niri", "msg", "--json", "windows"))


def focus_window(window_id):
    run("niri", "msg", "action", "focus-window", "--id", str(window_id))


def qutebrowser(command):
    """Runs command in the open qutebrowser and brings its window to focus, or starts one running it."""
    windows = [w for w in niri_windows() if w.get("app_id") == QUTE]
    if not windows:
        spawn("qutebrowser", command)
        return
    run("qutebrowser", command)
    # summon cycles when qutebrowser already has focus; the IPC went to that window anyway.
    if not any(w.get("is_focused") for w in windows):
        run("summon", QUTE, "qutebrowser")


def client_session(argv):
    """The herdr session a client's argv attaches to, as WezTerm's keys.lua reads it; None for anything but a client."""
    args = argv[1:]
    if not args:
        return "default"
    if len(args) == 2 and args[0] == "--session":
        return args[1]
    if len(args) == 3 and args[:2] == ["session", "attach"]:
        return args[2]
    return None


def herdr_clients():
    """(pid, session) of each local herdr client."""
    clients = []
    for proc in Path("/proc").iterdir():
        if not proc.name.isdigit():
            continue
        try:
            argv = (proc / "cmdline").read_bytes().split(b"\0")[:-1]
        except OSError:
            continue
        argv = [a.decode(errors="replace") for a in argv]
        if argv and Path(argv[0]).name == "herdr":
            session = client_session(argv)
            if session:
                clients.append((int(proc.name), session))
    return clients


def parent(pid):
    stat = Path(f"/proc/{pid}/stat").read_text()
    return int(stat.rsplit(")", 1)[1].split()[1])


def gui_of(pid):
    """The wezterm-gui process a pid runs under, or None."""
    while pid > 1:
        try:
            if Path(f"/proc/{pid}/comm").read_text().strip() == "wezterm-gui":
                return pid
            pid = parent(pid)
        except (OSError, IndexError, ValueError):
            return None
    return None


def match_windows(wez_ids, niri_ids):
    """WezTerm window id -> niri window id. Both number one gui's windows in creation order, so sorted they line up;
    with counts that differ the lists can't be trusted, and nothing maps."""
    wez, nir = sorted(set(wez_ids)), sorted(niri_ids)
    return dict(zip(wez, nir)) if len(wez) == len(nir) else {}


def focus_client(session):
    """Shows the WezTerm tab attached to session and focuses its window; False when no WezTerm shows it."""
    for pid, s in herdr_clients():
        if s != session:
            continue
        gui = gui_of(pid)
        if not gui:
            continue
        try:
            tty = os.readlink(f"/proc/{pid}/fd/0")
        except OSError:
            continue
        env = dict(os.environ, WEZTERM_UNIX_SOCKET=f"{os.environ.get('XDG_RUNTIME_DIR', '/tmp')}/wezterm/gui-sock-{gui}")
        panes = json.loads(run("wezterm", "cli", "list", "--format", "json", env=env))
        pane = next((p for p in panes if p.get("tty_name") == tty), None)
        if not pane:
            continue
        run("wezterm", "cli", "activate-tab", "--tab-id", str(pane["tab_id"]), env=env)
        mapping = match_windows([p["window_id"] for p in panes], [w["id"] for w in niri_windows() if w.get("pid") == gui])
        if pane["window_id"] in mapping:
            focus_window(mapping[pane["window_id"]])
        elif not any(w.get("is_focused") for w in niri_windows() if w.get("pid") == gui):
            # summon cycles when WezTerm already has focus, and a repeat mustn't move off the tab just shown.
            run("summon", "org.wezfurlong.wezterm", "wezterm")
        return True
    return False


def herdr_env(session):
    listing = json.loads(run("herdr", "session", "list", "--json"))
    found = next((s for s in listing.get("sessions", []) if s.get("name") == session), None)
    socket = found["socket_path"] if found else None
    env = {k: v for k, v in os.environ.items() if not k.startswith("HERDR_")}
    env["HERDR_SESSION"] = session
    if socket:
        env["HERDR_SOCKET_PATH"] = socket
    return env, bool(found and found.get("running"))


def snapshot(env):
    return json.loads(run("herdr", "api", "snapshot", env=env))["result"]["snapshot"]


def latest_claude(snap, directory):
    """The most recently active Claude pane whose directory is directory, or None."""
    claudes = [
        a
        for a in snap.get("agents", [])
        if a.get("agent") == "claude" and os.path.normpath(a.get("foreground_cwd") or a.get("cwd") or "") == directory
    ]
    if not claudes:
        return None
    return max(claudes, key=lambda a: a.get("state_change_seq", 0))["pane_id"]


def prompt_pane(snap, pane):
    tab = next((p["tab_id"] for p in snap.get("panes", []) if p["pane_id"] == pane), None)
    return next((p["pane_id"] for p in snap.get("panes", []) if p.get("tab_id") == tab and p.get("label") == "prompt"), None)


def agent(entry, scripts):
    directory = os.path.normpath(os.path.expanduser(entry["dir"]))
    if not os.path.isdir(directory):
        raise Fail(f"{directory} doesn't exist")
    session = entry["session"]
    env, running = herdr_env(session)
    shown = running and focus_client(session)
    if not shown:
        spawn("wezterm", "start", "--", "herdr", "--session", session)
        env, _ = herdr_env(session)
        for _ in range(50):
            try:
                snapshot(env)
                break
            except (Fail, ValueError, KeyError):
                time.sleep(0.2)
        else:
            raise Fail(f"herdr session {session} didn't start within 10s")
    snap = snapshot(env)
    pane = latest_claude(snap, directory)
    if pane is None:
        # The new-Claude-tab script, as herdr's ctrl+alt+t runs it, given the directory instead of a focused pane.
        subprocess.Popen([f"{scripts}/claude-prompt-tab", "--cwd", directory], env=env, start_new_session=True)
        return
    run("herdr", "agent", "focus", pane, env=env)
    prompt = prompt_pane(snap, pane)
    if prompt:
        run("herdr", "pane", "zoom", prompt, "--on", env=env)


def go(ident, config=None, scripts=None):
    config = config or sources.config_home()
    scripts = scripts or os.environ["GO_PALETTE_SCRIPTS"]
    kind, _, name = ident.partition(":")
    if kind == "oneoff" or kind == "agent":
        oneoffs, agents = sources.hand_kept(sources.hand_kept_path(config).read_text())
        entries = oneoffs if kind == "oneoff" else agents
        entry = next((e for e in entries if e["name"] == name), None)
        if entry is None:
            raise Fail(f"no {kind} named {name}")
        if kind == "oneoff":
            run("niri", "msg", "action", "spawn-sh", "--", entry["command"])
        else:
            agent(entry, scripts)
    elif kind == "quickmark":
        if name not in sources.quickmarks(sources.quickmarks_path(config).read_text()):
            raise Fail(f"no quickmark named {name}")
        qutebrowser(f":quickmark-load -t {name}")
    elif kind == "engine":
        engines = sources.searchengines(config / "qutebrowser")
        if name not in engines:
            raise Fail(f"no search engine {name}")
        qutebrowser(f":open -t {sources.base_url(engines[name])}")
    elif kind == "search":
        engines = sources.searchengines(config / "qutebrowser")
        found = sources.resolve(name, engines)
        if not found:
            raise Fail(f"no search engine in {name!r}")
        qutebrowser(f":open -t {sources.search_url(engines[found[0]], found[1])}")
    else:
        raise Fail(f"unknown destination {ident}")
