"""Unit tests for reading destinations, without qutebrowser, herdr or a compositor."""

import tempfile
import unittest
from pathlib import Path

from go_palette import go, sources

TOML = """
[[oneoff]]
name = "Claude in dots"
command = "wezterm start --cwd ~/nixos/dots"

[[oneoff]]
name = "no command"

[[agent]]
name = "nixos"
dir = "~/nixos"
session = "config"

[[agent]]
name = "osugacha"
dir = "~/dev/_osu/osugacha"
"""

QUICKMARKS = """gh https://github.com/
outlook work https://outlook.office.com/mail/?login_hint=a
my long name here https://example.com/a b

"""

CONFIG = """
config.load_autoconfig(False)
config.source("engines.py")
c.url.searchengines["late"] = "https://late.example/?q={}"
"""

ENGINES = """
c.url.searchengines = {
    "DEFAULT": "https://search.example/?q={}",
    "yt": "https://www.youtube.com/results?search_query={}",
    "g.m": "https://www.google.com/maps?q={}",
}
"""


def tree(**files):
    root = Path(tempfile.mkdtemp())
    for name, text in files.items():
        path = root / name.replace("__", "/")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text)
    return root


class HandKept(unittest.TestCase):
    def test_rows_and_defaults(self):
        oneoffs, agents = sources.hand_kept(TOML)
        self.assertEqual([o["name"] for o in oneoffs], ["Claude in dots"])
        self.assertEqual([(a["name"], a["session"]) for a in agents], [("nixos", "config"), ("osugacha", "default")])


class Quickmarks(unittest.TestCase):
    def test_names_with_spaces(self):
        marks = sources.quickmarks(QUICKMARKS)
        self.assertEqual(marks["gh"], "https://github.com/")
        self.assertEqual(marks["outlook work"], "https://outlook.office.com/mail/?login_hint=a")
        self.assertEqual(marks["my long name here https://example.com/a"], "b")
        self.assertEqual(len(marks), 3)


class Engines(unittest.TestCase):
    def setUp(self):
        self.root = tree(**{"config.py": CONFIG, "engines.py": ENGINES})

    def test_sourced_files_and_subscripts_without_default(self):
        engines = sources.searchengines(self.root)
        self.assertEqual(sorted(engines), ["g.m", "late", "yt"])

    def test_prefix_resolves(self):
        engines = sources.searchengines(self.root)
        self.assertEqual(sources.resolve("yt cats", engines), ("yt", "cats"))
        self.assertEqual(sources.resolve("  g.m  new york ", engines), ("g.m", "new york"))

    def test_unprefixed_text_yields_no_search(self):
        engines = sources.searchengines(self.root)
        for query in ["cats", "yt", "yt ", "DEFAULT cats", "youtube cats", ""]:
            self.assertIsNone(sources.resolve(query, engines), query)

    def test_url(self):
        url = sources.search_url("https://www.youtube.com/results?search_query={}", "cats & dogs/x")
        self.assertEqual(url, "https://www.youtube.com/results?search_query=cats%20%26%20dogs%2Fx")
        self.assertEqual(sources.search_url("https://x/?a={unquoted}&b={}", "{} a"), "https://x/?a={} a&b=%7B%7D%20a")
        self.assertEqual(sources.base_url("https://www.google.com/maps?q={}"), "https://www.google.com/")


class Load(unittest.TestCase):
    def test_order(self):
        root = tree(**{
            "go-palette__destinations.toml": TOML,
            "qutebrowser__quickmarks": QUICKMARKS,
            "qutebrowser__config.py": CONFIG,
            "qutebrowser__engines.py": ENGINES,
        })
        kinds = [r["kind"] for r in sources.load(root)]
        self.assertEqual(kinds, ["oneoff"] + ["agent"] * 2 + ["quickmark"] * 3 + ["engine"] * 3)
        self.assertIn("quickmark:outlook work", [r["id"] for r in sources.load(root)])

    def test_missing_source_keeps_the_rest(self):
        root = tree(**{"qutebrowser__quickmarks": QUICKMARKS, "qutebrowser__config.py": "c.url.searchengines = {"})
        self.assertEqual([r["kind"] for r in sources.load(root)], ["quickmark"] * 3)

    def test_broken_hand_kept_file_keeps_the_rest(self):
        root = tree(**{"go-palette__destinations.toml": "[[agent]\n", "qutebrowser__config.py": ENGINES})
        self.assertEqual([r["kind"] for r in sources.load(root)], ["engine"] * 2)


class Going(unittest.TestCase):
    def test_client_session(self):
        self.assertEqual(go.client_session(["herdr"]), "default")
        self.assertEqual(go.client_session(["/nix/store/x/bin/herdr", "--session", "config"]), "config")
        self.assertEqual(go.client_session(["herdr", "session", "attach", "work"]), "work")
        self.assertIsNone(go.client_session(["herdr", "server"]))
        self.assertIsNone(go.client_session(["herdr", "api", "snapshot"]))
        self.assertIsNone(go.client_session(["herdr", "--remote", "host"]))

    def test_windows_line_up_only_when_counts_match(self):
        self.assertEqual(go.match_windows([3, 0, 0], [273, 233]), {0: 233, 3: 273})
        self.assertEqual(go.match_windows([0, 3], [233]), {})

    def test_latest_claude_in_the_exact_directory(self):
        snap = {
            "agents": [
                {"agent": "claude", "cwd": "/r", "pane_id": "a", "state_change_seq": 5},
                {"agent": "claude", "foreground_cwd": "/r/", "cwd": "/x", "pane_id": "b", "state_change_seq": 9},
                {"agent": "claude", "cwd": "/r/sub", "pane_id": "c", "state_change_seq": 20},
                {"agent": "pi", "cwd": "/r", "pane_id": "d", "state_change_seq": 30},
            ],
            "panes": [{"pane_id": "b", "tab_id": "t"}, {"pane_id": "p", "tab_id": "t", "label": "prompt"}],
        }
        self.assertEqual(go.latest_claude(snap, "/r"), "b")
        self.assertIsNone(go.latest_claude(snap, "/nowhere"))
        self.assertEqual(go.prompt_pane(snap, "b"), "p")
        self.assertIsNone(go.prompt_pane(snap, "a"))


if __name__ == "__main__":
    unittest.main()
