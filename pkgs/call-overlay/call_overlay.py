"""call-overlay: one call window, floating small in a corner of whatever
workspace has focus. Niri has no sticky windows, so `follow` (a user service)
moves it there on every workspace change. Dragged elsewhere, it keeps that
spot, scaled to fit when it changes monitor.

  call-overlay pin      make the focused window the overlay; again to undo
  call-overlay hide     park it on the "hidden" workspace; again to show it
  call-overlay focus    focus the overlay; again to go back
  call-overlay big      near full screen over your work; again for the corner
  call-overlay follow   the service
"""

import json
import os
import socket
import sys
import time

# 16:9, big enough to read a screen share on the desktop's monitors.
WIDTH, HEIGHT, MARGIN = 640, 360, 16
BIG_PERCENT = 90.0
# ~/nixos/dots/scripts/scratch hides windows here; niri has no minimize.
HIDDEN_WS = "hidden"
STATE = os.path.join(os.environ.get("XDG_RUNTIME_DIR", "/tmp"),
                     "call-overlay.json")


def connect():
    s = socket.socket(socket.AF_UNIX)
    s.connect(os.environ["NIRI_SOCKET"])
    return s


def request(req):
    with connect() as s:
        s.sendall((json.dumps(req) + "\n").encode())
        reply = json.loads(s.makefile().readline())
    if "Err" in reply:
        raise RuntimeError(f"niri: {reply['Err']}")
    return reply["Ok"]


def action(name, **args):
    return request({"Action": {name: args}})


def load():
    try:
        with open(STATE) as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def save(state):
    if state is None:
        try:
            os.remove(STATE)
        except FileNotFoundError:
            pass
        return
    with open(STATE, "w") as f:
        json.dump(state, f)


def windows():
    return {w["id"]: w for w in request("Windows")["Windows"]}


def overlay():
    """The saved overlay state, or None once its window is gone."""
    state = load()
    if state and state["id"] not in windows():
        save(None)
        return None
    return state


def resize(win_id, width, height):
    """Ask for a size and wait for the app to take it.

    The app resizes on its own time, and placing needs the new size. Apps with
    a bigger minimum never reach it, hence the cap.
    """
    before = windows()[win_id]["layout"]["window_size"]
    action("SetWindowWidth", id=win_id, change=width)
    action("SetWindowHeight", id=win_id, change=height)
    target = [width.get("SetFixed"), height.get("SetFixed")]
    for _ in range(20):
        now = windows()[win_id]["layout"]["window_size"]
        if now != before or now == target:
            break
        time.sleep(0.05)


def corner(win_id):
    """Bottom-right corner, MARGIN from both edges of the working area.

    Niri's IPC doesn't report the working area (the output minus bars), so
    push the window to the far edge, where niri clamps it to leave
    clamp(size / 4, 10, 75) px on screen (Data::recompute_logical_pos in
    niri's src/layout/floating.rs), then step back the rest of the way.

    shortcut: hardcodes niri's clamp; if a niri update changes it the
    overlay lands off by up to 75 px, so re-check it then.
    """
    w, h = windows()[win_id]["layout"]["tile_size"]
    action("MoveFloatingWindow", id=win_id,
           x={"SetProportion": 100.0}, y={"SetProportion": 100.0})
    action("MoveFloatingWindow", id=win_id,
           x={"AdjustFixed": -(w + MARGIN - on_screen(w))},
           y={"AdjustFixed": -(h + MARGIN - on_screen(h))})


def on_screen(size):
    return min(max(size / 4, 10), 75)


def geometry(win_id):
    """The tile's top-left on its output (None unless floating), its size, and
    the output's size, all logical px."""
    win = windows()[win_id]
    ws = next(w for w in request("Workspaces")["Workspaces"]
              if w["id"] == win["workspace_id"])
    out = request("Outputs")["Outputs"][ws["output"]]["logical"]
    return (win["layout"]["tile_pos_in_workspace_view"],
            win["layout"]["tile_size"], (out["width"], out["height"]))


def remember(state):
    """Note the spot the user dragged the overlay to, if they did.

    A drag isn't announced, so compare with where it was last placed. The
    spot is, per axis, how far along the room it has to move it sits (0 at
    the left or top edge, 1 at the right or bottom), so it maps onto an
    output of another size and orientation and stays fully on screen.

    shortcut: measured against the whole output, as niri's IPC doesn't
    report the working area; a dragged overlay lands off by up to a bar's
    width on another output. The default corner is exact.
    """
    pos, size, out = geometry(state["id"])
    placed = state.get("placed")
    if pos is None or placed and all(abs(a - b) < 1
                                     for a, b in zip(pos, placed)):
        return
    state["spot"] = [min(max(p / (o - s), 0.0), 1.0) if o > s else 0.0
                     for p, s, o in zip(pos, size, out)]


def go_to_spot(win_id, spot):
    """Move to the remembered spot, relative to where niri has it now, as
    niri's absolute moves count from the unreported working area."""
    pos, size, out = geometry(win_id)
    x, y = (f * max(o - s, 0) - p for f, p, s, o in zip(spot, pos, size, out))
    action("MoveFloatingWindow", id=win_id,
           x={"AdjustFixed": x}, y={"AdjustFixed": y})


def place(state, sized=False):
    """Size and position for the state's mode; sized skips the resize, for a
    window that stayed on the same output, where niri kept its position.
    Notes in the state where a small overlay was put; save it after."""
    win_id = state["id"]
    if state.get("big"):
        if not sized:
            # Of the working area, so it fits whichever monitor it's on.
            resize(win_id, {"SetProportion": BIG_PERCENT},
                   {"SetProportion": BIG_PERCENT})
        action("CenterWindow", id=win_id)
        return
    if not sized:
        resize(win_id, {"SetFixed": WIDTH}, {"SetFixed": HEIGHT})
        if state.get("spot"):
            go_to_spot(win_id, state["spot"])
        else:
            corner(win_id)
    state["placed"] = geometry(win_id)[0]


def bring_here(state, resize_anyway=False):
    workspaces = {w["id"]: w for w in request("Workspaces")["Workspaces"]}
    focused = next(w for w in workspaces.values() if w["is_focused"])
    current = workspaces[windows()[state["id"]]["workspace_id"]]
    if current["id"] != focused["id"]:
        action("MoveWindowToWorkspace", window_id=state["id"],
               reference={"Id": focused["id"]}, focus=False)
    place(state, sized=not resize_anyway
          and current["output"] == focused["output"])


def pin():
    focused = request("FocusedWindow")["FocusedWindow"]
    state = overlay()
    if state:
        action("MoveWindowToTiling", id=state["id"])
        save(None)
        if focused and focused["id"] == state["id"]:
            return
    if not focused:
        return
    state = {"id": focused["id"], "hidden": False, "big": False}
    action("MoveWindowToFloating", id=state["id"])
    place(state)
    save(state)


def hide():
    state = overlay()
    if not state:
        return
    if not state["hidden"] and not state["big"]:
        remember(state)
    state["hidden"] = not state["hidden"]
    state["big"] = False
    save(state)
    if state["hidden"]:
        action("MoveWindowToWorkspace", window_id=state["id"],
               reference={"Name": HIDDEN_WS}, focus=False)
    else:
        bring_here(state, resize_anyway=True)
        save(state)


def focus():
    state = overlay()
    if not state:
        return
    focused = request("FocusedWindow")["FocusedWindow"]
    if focused and focused["id"] == state["id"]:
        action("FocusWindowPrevious")
    else:
        if state["hidden"]:
            hide()
        action("FocusWindow", id=state["id"])


def big():
    state = overlay()
    if not state:
        return
    if state["hidden"]:
        state.update(hidden=False, big=True)
        save(state)
        bring_here(state, resize_anyway=True)
        return
    if not state["big"]:
        remember(state)
    state["big"] = not state["big"]
    save(state)
    place(state)
    save(state)


def on_event(event):
    if not event.get("WorkspaceActivated", {}).get("focused"):
        return
    state = overlay()
    if state and not state["hidden"]:
        if not state["big"]:
            remember(state)
        bring_here(state)
        save(state)


def follow():
    with connect() as s:
        s.sendall(b'"EventStream"\n')
        lines = s.makefile()
        lines.readline()  # the reply to the request itself
        for line in lines:
            try:
                on_event(json.loads(line))
            except (RuntimeError, KeyError, StopIteration) as e:
                # The window closed mid-move; the next event starts clean.
                print(f"call-overlay: {e}", file=sys.stderr)


def main():
    cmds = {"pin": pin, "hide": hide, "focus": focus, "big": big,
            "follow": follow}
    if len(sys.argv) != 2 or sys.argv[1] not in cmds:
        sys.exit(__doc__)
    cmds[sys.argv[1]]()


if __name__ == "__main__":
    main()
