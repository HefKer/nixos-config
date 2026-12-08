"""Unit tests for command items: rank, replace, handled and dropped places, without herdr or niri."""

import os
import subprocess
import tempfile
import unittest
from unittest import mock

os.environ["ATTENTION_STATE_DIR"] = tempfile.mkdtemp()

from attention import bands, commands, store  # noqa: E402
from attention.herdr import Agent  # noqa: E402
from attention.ranking import build, requeue  # noqa: E402

SOCKET = "/run/herdr/sessions/work/herdr.sock"


def pane(pane_id, terminal, tab="t1"):
    return {"pane_id": pane_id, "terminal_id": terminal, "tab_id": tab, "workspace_id": "w1"}


def snap(*panes, focused=None):
    return {
        "panes": list(panes),
        "focused_pane_id": focused,
        "workspaces": [{"workspace_id": "w1", "label": "nixos"}],
        "tabs": [{"tab_id": "t1", "label": "build"}],
    }


def ran(code):
    return subprocess.CompletedProcess([], code, "", "")


def blocked_agent():
    return Agent("default", "/sock", "p-a", "a", "claude", "blocked", 1, None, None, "title", "ws · tab", False)


def never(_):
    return False


class Commands(unittest.TestCase):
    def setUp(self):
        with store.locked() as state:
            state.agents.clear()
            state.messages.clear()
            state.commands.clear()
        self.snap = snap(pane("w1:p1", "term_1"), pane("w1:p2", "term_2"), focused="w1:p2")
        self.watching = 1
        self.patches = [
            mock.patch.object(commands.herdr, "request", lambda path, method, params: {"snapshot": self.snap}),
            mock.patch.object(commands.herdr, "agent_notify", lambda socket, *args: ran(self.watching)),
        ]
        for patch in self.patches:
            patch.start()

    def tearDown(self):
        for patch in self.patches:
            patch.stop()

    def finish(self, line, status, now, pane_id="w1:p1", ms=45_000):
        env = {"HERDR_PANE_ID": pane_id, "HERDR_SOCKET_PATH": SOCKET}
        return commands.finished(line, status, ms, 4242, env, now)

    def queue(self, live=(), now=100):
        with store.locked() as state:
            return build(state, list(live), now, never)

    def test_an_unseen_command_is_a_done_band_item_naming_its_outcome(self):
        done = self.finish("nix build .#attention", 0, 1)
        failed = self.finish("nrs", 1, 2, "w1:p2")
        self.assertEqual((done["id"], done["band"]), ("command/work/term_1", bands.DONE_AGENT))
        self.assertEqual(done["title"], "✓ nix build .#attention done")
        self.assertEqual(failed["title"], "✗ nrs failed (1)")
        self.assertEqual(done["detail"], "ran 45s · work · nixos · build")

    def test_a_watched_command_is_no_item(self):
        self.watching = 0
        self.snap["focused_pane_id"] = "w1:p1"
        self.assertIsNone(self.finish("sleep 40", 0, 1))
        self.assertEqual(self.queue(), [])

    def test_a_failed_command_ranks_above_a_succeeded_one_and_below_a_blocked_agent(self):
        self.finish("sleep 40", 0, 1)
        self.finish("sleep 40; false", 1, 2, "w1:p2")
        queue = self.queue([blocked_agent()])
        self.assertEqual([item["kind"] for item in queue], ["agent", "command", "command"])
        self.assertEqual([item.get("failed") for item in queue[1:]], [True, False])

    def test_skipping_puts_a_command_behind_its_peers(self):
        self.finish("a", 0, 1)
        self.finish("b", 0, 2, "w1:p2")
        first = self.queue()[0]
        with store.locked() as state:
            requeue(state, first, 3)
        self.assertEqual([item["title"] for item in self.queue()], ["✓ b done", "✓ a done"])

    def test_a_newer_command_in_the_same_pane_replaces_the_item(self):
        self.finish("first", 1, 1)
        self.finish("second", 0, 2)
        self.assertEqual([item["title"] for item in self.queue()], ["✓ second done"])

    def test_going_handles_it_and_focuses_the_pane(self):
        item = self.finish("sleep 40", 0, 1)
        calls = []
        with mock.patch.object(commands.herdr, "agent_notify", lambda socket, *args: calls.append((socket, *args)) or ran(0)):
            commands.go(item)
        self.assertEqual(calls, [(SOCKET, "focus", "w1:p1")])
        self.assertEqual(self.queue(), [])

    def test_seen_only_when_the_pane_is_in_view_and_its_terminal_focused(self):
        item = self.finish("sleep 40", 0, 1)
        snaps = {"work": (SOCKET, self.snap)}
        self.assertFalse(commands.seen(item, snaps))
        self.snap["focused_pane_id"] = "w1:p1"
        self.assertFalse(commands.seen(item, snaps))
        self.watching = 0
        self.assertTrue(commands.seen(item, snaps))

    def test_a_failed_command_leads_done_agents_until_skipped(self):
        done = Agent("default", "/sock", "p-d", "d", "claude", "done", 1, 1, None, "title", "ws · tab", False)
        self.queue([done], now=0)
        self.finish("a", 0, 1)
        self.finish("b", 1, 2, "w1:p2")
        queue = self.queue([done])
        self.assertEqual([item["title"] for item in queue], ["✗ b failed (1)", "claude finished", "✓ a done"])
        with store.locked() as state:
            requeue(state, queue[0], 3)
        self.assertEqual([item["title"] for item in self.queue([done])], ["claude finished", "✓ a done", "✗ b failed (1)"])

    def test_a_prompt_pane_focused_over_it_hides_the_pane(self):
        self.watching = 0
        self.snap["panes"].append(pane("w1:p3", "term_3") | {"label": "prompt"})
        self.snap["focused_pane_id"] = "w1:p3"
        self.assertIsNotNone(self.finish("sleep 40", 0, 1))

    def test_a_failed_jump_keeps_the_item(self):
        item = self.finish("sleep 40", 0, 1)
        self.watching = 1
        with self.assertRaises(commands.herdr.HerdrError):
            commands.go(item)
        self.assertEqual(len(self.queue()), 1)

    def test_a_closed_pane_drops_its_item_and_a_moved_one_follows(self):
        self.finish("a", 0, 1)
        self.finish("b", 0, 2, "w1:p2")
        moved = snap(pane("w2:p9", "term_2"))
        with store.locked() as state:
            commands.prune(state.commands, {"work": (SOCKET, moved)}, set())
            self.assertEqual(list(state.commands), ["command/work/term_2"])
            self.assertEqual(state.commands["command/work/term_2"]["pane_id"], "w2:p9")

    def test_a_session_that_does_not_answer_keeps_its_items(self):
        self.finish("a", 0, 1)
        with store.locked() as state:
            commands.prune(state.commands, {}, {"work"})
            self.assertEqual(len(state.commands), 1)
            commands.prune(state.commands, {}, set())
            self.assertEqual(state.commands, {})

    def test_outside_herdr_the_shell_keys_the_item_until_it_exits(self):
        with mock.patch.object(commands, "started", lambda pid: 77):
            item = commands.finished("sleep 40", 0, 45_000, 4242, {}, 1)
        self.assertEqual((item["id"], item["place"]), ("command/shell/4242", "terminal"))
        with store.locked() as state:
            commands.prune(state.commands, {}, set(), started=lambda pid: 77)
            self.assertEqual(len(state.commands), 1)
            # The pid reused by another process, or gone.
            commands.prune(state.commands, {}, set(), started=lambda pid: 78)
            self.assertEqual(state.commands, {})

    def test_no_window_holding_the_shell_means_no_item(self):
        self.watching = 2
        self.assertIsNone(commands.finished("sleep 40", 0, 45_000, 4242, {}, 1))

    def test_durations_and_long_lines_read_short(self):
        self.assertEqual([commands.duration(ms) for ms in (30_000, 125_000, 7_380_000)], ["30s", "2m 05s", "2h 03m"])
        self.assertEqual(len(commands.short("x" * 100)), 40)


if __name__ == "__main__":
    unittest.main()
