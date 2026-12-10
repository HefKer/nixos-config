"""Unit tests for call-overlay's toggles and placement, against a fake niri."""

import importlib.util
import os
import sys
import tempfile
import unittest

spec = importlib.util.spec_from_file_location("call_overlay", sys.argv.pop(1))
co = importlib.util.module_from_spec(spec)
spec.loader.exec_module(co)


class FakeNiri:
    """The desktop's two outputs, landscape with a 40 px top bar and portrait,
    plus "hidden"; the app takes any size at once. Floating positions follow
    niri 26.04's src/layout/floating.rs: absolute moves count from the working
    area, a move or resize clamps, and a move to another output keeps the
    position as a fraction of the working area."""

    AREA = {"DP-1": (0, 40, 2560, 1400), "DP-2": (0, 0, 1080, 1920)}

    def __init__(self):
        self.outputs = {
            "DP-1": {"name": "DP-1", "logical": {"x": 1080, "y": 251, "width": 2560,
                     "height": 1440, "scale": 1.0, "transform": "Normal"}},
            "DP-2": {"name": "DP-2", "logical": {"x": 0, "y": 0, "width": 1080,
                     "height": 1920, "scale": 1.0, "transform": "90"}},
        }
        self.workspaces = {
            1: {"id": 1, "output": "DP-1", "is_focused": True, "name": None},
            2: {"id": 2, "output": "DP-1", "is_focused": False, "name": None},
            3: {"id": 3, "output": "DP-2", "is_focused": False, "name": None},
            9: {"id": 9, "output": "DP-1", "is_focused": False, "name": "hidden"},
        }
        self.windows = {
            5: {"id": 5, "workspace_id": 1, "is_floating": False,
                "layout": {"window_size": [1000, 800], "tile_size": [1000, 800],
                           "tile_pos_in_workspace_view": None}},
        }
        self.focused = 5
        self.actions = []

    def focus_workspace(self, ws_id):
        for w in self.workspaces.values():
            w["is_focused"] = w["id"] == ws_id

    def area(self, win):
        return self.AREA[self.workspaces[win["workspace_id"]]["output"]]

    def set_pos(self, win, x, y):
        """Like Data::recompute_logical_pos: keep a quarter (10 to 75 px) on screen."""
        ax, ay, aw, ah = self.area(win)
        pos = []
        for p, a, length, size in ((x, ax, aw, win["layout"]["tile_size"][0]),
                                   (y, ay, ah, win["layout"]["tile_size"][1])):
            off = max(0, size - co.on_screen(size))
            pos.append(min(max(p - a, -off), length - size + off) + a)
        win["layout"]["tile_pos_in_workspace_view"] = pos

    def pos(self):
        return self.windows[5]["layout"]["tile_pos_in_workspace_view"]

    def drag(self, x, y):
        """The user moves it with the mouse, which niri doesn't announce."""
        self.set_pos(self.windows[5], x, y)

    def names(self):
        return [next(iter(a)) for a in self.actions]

    def request(self, req):
        if req == "Windows":
            return {"Windows": list(self.windows.values())}
        if req == "Workspaces":
            return {"Workspaces": list(self.workspaces.values())}
        if req == "FocusedWindow":
            return {"FocusedWindow": self.windows.get(self.focused)}
        if req == "Outputs":
            return {"Outputs": self.outputs}
        self.actions.append(req["Action"])
        (name, args), = req["Action"].items()
        win = self.windows.get(args.get("id", args.get("window_id")))
        layout = win["layout"] if win else None
        if name in ("SetWindowWidth", "SetWindowHeight"):
            axis = 0 if name == "SetWindowWidth" else 1
            size = args["change"].get("SetFixed", 1700)
            layout["window_size"][axis] = size
            layout["tile_size"][axis] = size
            if layout["tile_pos_in_workspace_view"]:
                self.set_pos(win, *layout["tile_pos_in_workspace_view"])
        elif name == "MoveWindowToWorkspace":
            ref = args["reference"]
            old = self.area(win)
            win["workspace_id"] = ref["Id"] if "Id" in ref else next(
                w["id"] for w in self.workspaces.values() if w["name"] == ref["Name"])
            new = self.area(win)
            if layout["tile_pos_in_workspace_view"]:
                x, y = layout["tile_pos_in_workspace_view"]
                self.set_pos(win, new[0] + (x - old[0]) / old[2] * new[2],
                             new[1] + (y - old[1]) / old[3] * new[3])
        elif name == "MoveWindowToFloating":
            win["is_floating"] = True
            self.center(win)
        elif name == "MoveWindowToTiling":
            win["is_floating"] = False
            layout["tile_pos_in_workspace_view"] = None
        elif name == "CenterWindow":
            self.center(win)
        elif name == "MoveFloatingWindow":
            area = self.area(win)
            pos = []
            for axis, change in enumerate((args["x"], args["y"])):
                (kind, value), = change.items()
                start, length = area[axis], area[axis + 2]
                pos.append({"SetFixed": lambda: value + start,
                            "SetProportion": lambda: length * value / 100 + start,
                            "AdjustFixed": lambda: layout["tile_pos_in_workspace_view"][axis]
                            + value}[kind]())
            self.set_pos(win, *pos)
        return {"Handled": None}

    def center(self, win):
        ax, ay, aw, ah = self.area(win)
        w, h = win["layout"]["tile_size"]
        self.set_pos(win, ax + (aw - w) / 2, ay + (ah - h) / 2)


class FakeNiriTest(unittest.TestCase):
    def setUp(self):
        self.niri = FakeNiri()
        co.request = self.niri.request
        co.time.sleep = lambda _: None
        fd, co.STATE = tempfile.mkstemp()
        os.close(fd)
        os.remove(co.STATE)

    def tearDown(self):
        co.save(None)

    def win(self):
        return self.niri.windows[5]


class OverlayTest(FakeNiriTest):
    def test_on_screen_clamps(self):
        self.assertEqual(co.on_screen(16), 10)
        self.assertEqual(co.on_screen(200), 50)
        self.assertEqual(co.on_screen(640), 75)

    def test_pin_floats_small_in_the_corner(self):
        co.pin()
        self.assertTrue(self.win()["is_floating"])
        self.assertEqual(self.win()["layout"]["window_size"], [640, 360])
        moves = [a["MoveFloatingWindow"] for a in self.niri.actions if "MoveFloatingWindow" in a]
        self.assertEqual(moves[-1]["x"], {"AdjustFixed": -(640 + 16 - 75)})
        self.assertEqual(moves[-1]["y"], {"AdjustFixed": -(360 + 16 - 75)})
        self.assertEqual(co.load(), {"id": 5, "hidden": False, "big": False,
                                     "placed": [2560 - 640 - 16, 1440 - 360 - 16]})

    def test_pin_again_unpins(self):
        co.pin()
        co.pin()
        self.assertFalse(self.win()["is_floating"])
        self.assertIsNone(co.load())

    def test_closed_window_forgets_the_overlay(self):
        co.pin()
        del self.niri.windows[5]
        self.assertIsNone(co.overlay())
        self.assertIsNone(co.load())

    def test_follow_brings_it_to_the_focused_workspace(self):
        co.pin()
        self.niri.focus_workspace(3)
        co.on_event({"WorkspaceActivated": {"id": 3, "focused": True}})
        self.assertEqual(self.win()["workspace_id"], 3)

    def test_follow_ignores_unfocused_activations(self):
        co.pin()
        co.on_event({"WorkspaceActivated": {"id": 2, "focused": False}})
        self.assertEqual(self.win()["workspace_id"], 1)

    def test_same_output_skips_the_resize(self):
        co.pin()
        self.niri.actions.clear()
        self.niri.focus_workspace(2)
        co.on_event({"WorkspaceActivated": {"id": 2, "focused": True}})
        self.assertNotIn("SetWindowWidth", self.niri.names())

    def test_hide_parks_it_and_follow_leaves_it(self):
        co.pin()
        co.hide()
        self.assertEqual(self.win()["workspace_id"], 9)
        self.niri.focus_workspace(3)
        co.on_event({"WorkspaceActivated": {"id": 3, "focused": True}})
        self.assertEqual(self.win()["workspace_id"], 9)

    def test_show_comes_back_small_where_you_are(self):
        co.pin()
        co.big()
        co.hide()
        self.niri.focus_workspace(3)
        co.hide()
        self.assertEqual(self.win()["workspace_id"], 3)
        self.assertEqual(self.win()["layout"]["window_size"], [640, 360])
        self.assertFalse(co.load()["big"])

    def test_big_toggles_and_centres(self):
        co.pin()
        co.big()
        self.assertIn({"SetWindowWidth": {"id": 5, "change": {"SetProportion": 90.0}}},
                      self.niri.actions)
        self.assertEqual(self.niri.names()[-1], "CenterWindow")
        co.big()
        self.assertEqual(self.win()["layout"]["window_size"], [640, 360])
        self.assertFalse(co.load()["big"])

    def test_big_while_hidden_shows_it_big(self):
        co.pin()
        co.hide()
        co.big()
        self.assertEqual(self.win()["workspace_id"], 1)
        state = co.load()
        self.assertFalse(state["hidden"])
        self.assertTrue(state["big"])

    def test_big_keeps_focus_where_it_is(self):
        co.pin()
        co.big()
        self.assertNotIn("FocusWindow", self.niri.names())

    def test_focus_and_back(self):
        co.pin()
        self.niri.focused = None
        co.focus()
        self.assertEqual(self.niri.names()[-1], "FocusWindow")
        self.niri.focused = 5
        co.focus()
        self.assertEqual(self.niri.names()[-1], "FocusWindowPrevious")

    def test_focus_shows_a_hidden_overlay(self):
        co.pin()
        co.hide()
        self.niri.focused = None
        co.focus()
        self.assertEqual(self.win()["workspace_id"], 1)
        self.assertFalse(co.load()["hidden"])


class RememberedSpotTest(FakeNiriTest):
    """Where it sits once the user drags it: DP-1 is 2560x1440, DP-2 1080x1920."""

    def switch(self, ws_id):
        self.niri.focus_workspace(ws_id)
        co.on_event({"WorkspaceActivated": {"id": ws_id, "focused": True}})

    def assertFullyOn(self, width, height):
        x, y = self.niri.pos()
        w, h = self.win()["layout"]["tile_size"]
        self.assertTrue(0 <= x <= width - w and 0 <= y <= height - h, (x, y))

    def test_never_moved_stays_in_the_corner_everywhere(self):
        co.pin()
        self.assertEqual(self.niri.pos(), [1904, 1064])
        self.switch(2)
        self.assertEqual(self.niri.pos(), [1904, 1064])
        self.switch(3)
        self.assertEqual(self.niri.pos(), [1080 - 640 - 16, 1920 - 360 - 16])
        self.switch(1)
        self.assertEqual(self.niri.pos(), [1904, 1064])
        self.assertNotIn("spot", co.load())

    def test_same_output_keeps_the_dragged_spot(self):
        co.pin()
        self.niri.drag(16, 56)
        self.niri.actions.clear()
        self.switch(2)
        self.assertEqual(self.niri.pos(), [16, 56])
        self.assertNotIn("MoveFloatingWindow", self.niri.names())

    def test_other_output_gets_the_equivalent_spot(self):
        co.pin()
        self.niri.drag(16, 56)
        self.switch(3)
        self.assertEqual(self.niri.pos(), [16 / 1920 * 440, 56 / 1080 * 1560])
        self.assertFullyOn(1080, 1920)
        self.switch(1)
        self.assertAlmostEqual(self.niri.pos()[0], 16)
        self.assertAlmostEqual(self.niri.pos()[1], 56)

    def test_a_spot_too_far_out_for_the_other_output_still_fits(self):
        co.pin()
        self.niri.drag(2400, 0)  # partly off the right edge
        self.switch(3)
        self.assertEqual(self.niri.pos(), [1080 - 640, 0])
        self.assertFullyOn(1080, 1920)

    def test_big_and_back_returns_to_the_spot(self):
        co.pin()
        self.niri.drag(300, 200)
        co.big()
        self.assertNotEqual(self.niri.pos(), [300, 200])
        co.big()
        self.assertEqual(self.niri.pos(), [300, 200])

    def test_hide_and_show_returns_to_the_spot(self):
        co.pin()
        self.niri.drag(300, 200)
        co.hide()
        co.hide()
        self.assertEqual(self.niri.pos(), [300, 200])

    def test_hide_and_show_on_the_other_output(self):
        co.pin()
        self.niri.drag(300, 200)
        co.hide()
        self.niri.focus_workspace(3)
        co.hide()
        self.assertEqual(self.niri.pos(), [300 / 1920 * 440, 200 / 1080 * 1560])

    def test_a_new_pin_starts_in_the_corner(self):
        co.pin()
        self.niri.drag(300, 200)
        self.switch(2)
        co.pin()
        co.pin()
        self.assertEqual(self.niri.pos(), [1904, 1064])


if __name__ == "__main__":
    unittest.main()
