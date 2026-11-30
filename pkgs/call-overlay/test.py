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
    """Two outputs with one workspace each, plus "hidden"; the app takes any size at once."""

    def __init__(self):
        self.workspaces = {
            1: {"id": 1, "output": "DP-1", "is_focused": True, "name": None},
            2: {"id": 2, "output": "DP-1", "is_focused": False, "name": None},
            3: {"id": 3, "output": "DP-3", "is_focused": False, "name": None},
            9: {"id": 9, "output": "DP-1", "is_focused": False, "name": "hidden"},
        }
        self.windows = {
            5: {"id": 5, "workspace_id": 1, "is_floating": False,
                "layout": {"window_size": [1000, 800], "tile_size": [1000, 800]}},
        }
        self.focused = 5
        self.actions = []

    def focus_workspace(self, ws_id):
        for w in self.workspaces.values():
            w["is_focused"] = w["id"] == ws_id

    def names(self):
        return [next(iter(a)) for a in self.actions]

    def request(self, req):
        if req == "Windows":
            return {"Windows": list(self.windows.values())}
        if req == "Workspaces":
            return {"Workspaces": list(self.workspaces.values())}
        if req == "FocusedWindow":
            return {"FocusedWindow": self.windows.get(self.focused)}
        self.actions.append(req["Action"])
        (name, args), = req["Action"].items()
        win = self.windows.get(args.get("id", args.get("window_id")))
        if name in ("SetWindowWidth", "SetWindowHeight"):
            axis = 0 if name == "SetWindowWidth" else 1
            size = args["change"].get("SetFixed", 1700)
            win["layout"]["window_size"][axis] = size
            win["layout"]["tile_size"][axis] = size
        elif name == "MoveWindowToWorkspace":
            ref = args["reference"]
            win["workspace_id"] = ref["Id"] if "Id" in ref else next(
                w["id"] for w in self.workspaces.values() if w["name"] == ref["Name"])
        elif name == "MoveWindowToFloating":
            win["is_floating"] = True
        elif name == "MoveWindowToTiling":
            win["is_floating"] = False
        return {"Handled": None}


class OverlayTest(unittest.TestCase):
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
        self.assertEqual(co.load(), {"id": 5, "hidden": False, "big": False})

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
        self.assertEqual(co.load(), {"id": 5, "hidden": False, "big": True})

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


if __name__ == "__main__":
    unittest.main()
