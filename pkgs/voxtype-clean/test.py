"""Unit tests for voxtype-clean's guards, fallbacks, spoken-command skip and refining."""

import importlib.util
import json
import os
import stat
import socket
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

SCRIPT = sys.argv.pop(1)
os.environ["XDG_STATE_HOME"] = tempfile.mkdtemp()
spec = importlib.util.spec_from_file_location("voxtype_clean", SCRIPT)
vc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vc)
WL_COPY, DMS = vc.WL_COPY, vc.DMS

RAW = "I opened Western and split the pains, then committed the change to the report"


def dead_url():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        port = s.getsockname()[1]
    return f"http://127.0.0.1:{port}/v1/chat/completions"


def run(stdin, runtime, url, **extra):
    env = dict(os.environ, XDG_RUNTIME_DIR=runtime, XDG_CONFIG_HOME=runtime, VOXTYPE_CLEAN_URL=url, **extra)
    return subprocess.run([sys.executable, SCRIPT], input=stdin, env=env,
                          capture_output=True, text=True, timeout=10)


class Guard(unittest.TestCase):
    def test_single_word_fix_passes(self):
        self.assertIsNone(vc.guard("the pains are split", "The panes are split."))

    def test_heard_word_merged_into_a_term_passes(self):
        self.assertIsNone(vc.guard("it runs over tail scale now", "It runs over Tailscale now."))

    def test_stutter_may_go(self):
        self.assertIsNone(vc.guard("I I think so", "I think so."))

    def test_rephrased_is_rejected(self):
        self.assertIsNotNone(vc.guard(RAW, "I launched WezTerm, divided its panes and pushed my change to the repo"))

    def test_truncated_is_rejected(self):
        self.assertIsNotNone(vc.guard(RAW, "I opened WezTerm and split the panes."))

    def test_dropped_word_is_rejected(self):
        self.assertEqual(vc.guard("so it is the one", "So it is one."), "dropped words")

    def test_added_word_is_rejected(self):
        self.assertEqual(vc.guard("it is the one", "It is really the one."), "added words")

    def test_answer_is_rejected(self):
        self.assertIsNotNone(vc.guard("what is the capital of France", "The capital of France is Paris."))

    def test_unlike_replacement_is_rejected(self):
        self.assertEqual(vc.guard("check the piracy settings", "Check the profile settings."),
                         "a replacement unlike the word heard")


class Clean(unittest.TestCase):
    def test_bad_answer_falls_back_to_raw(self):
        ask, vc.ask = vc.ask, lambda text, context, vocab, agent=None: "Sure! Here is the corrected text."
        try:
            text, reason = vc.clean(RAW, None, "")
        finally:
            vc.ask = ask
        self.assertEqual(text, RAW)
        self.assertIsNotNone(reason)

    def test_vocabulary_reads_prompt_and_replacement_targets(self):
        with tempfile.NamedTemporaryFile("w", suffix=".toml", delete=False) as f:
            f.write('[whisper]\ninitial_prompt = "NixOS, niri."\n'
                    '[text.replacements]\n"herder" = "herdr"\n" slash " = "/"\n"nicks" = "nixos"\n')
        vocab = vc.vocabulary(f.name)
        self.assertTrue(vocab.startswith("NixOS, niri, herdr, "))
        self.assertNotIn("/", vocab)


class Command(unittest.TestCase):
    def setUp(self):
        self.runtime = tempfile.mkdtemp()

    def test_server_down_prints_raw_fast_and_fails(self):
        start = time.monotonic()
        got = run(RAW, self.runtime, dead_url())
        self.assertLess(time.monotonic() - start, 2)
        self.assertEqual((got.returncode, got.stdout), (1, RAW))
        self.assertIn("model failed", got.stderr)
        self.assertNotIn("Western", got.stderr)

    def test_spoken_command_take_is_passed_through(self):
        os.mkdir(os.path.join(self.runtime, "voxtype"))
        with open(os.path.join(self.runtime, "voxtype", "output_mode_override"), "w") as f:
            f.write("file:/run/user/1000/voxtype-command.txt\n")
        got = run("Meme save.", self.runtime, dead_url())
        self.assertEqual((got.returncode, got.stdout, got.stderr), (0, "Meme save.", ""))


# A rambly take, made up: 48 words, so over the refine floor.
RAMBLY = ("So I think, like, the thing is, I mean the dictation, when I talk "
          "it just kind of, it types everything I say, all the ums and the, "
          "you know, the restarts, and I would like it to, I mean ideally it "
          "would tidy that up, tidy it into what I meant")
REFINED = ("I'd like dictation to tidy what I say: right now it types "
           "everything,\nums and restarts included, instead of what I meant.")


def fake_tool(directory, name, body):
    path = os.path.join(directory, name)
    with open(path, "w") as f:
        f.write("#!/bin/sh\n" + body + "\n")
    os.chmod(path, 0o755)
    return path


class GuardRefined(unittest.TestCase):
    def test_valid_restructure_with_new_lines_passes(self):
        self.assertIsNone(vc.guard_refined(RAMBLY, REFINED))

    def test_preamble_is_rejected(self):
        self.assertEqual(vc.guard_refined(RAMBLY, "Here's the tidied text: " + REFINED), "preamble")

    def test_preamble_word_the_speaker_used_passes(self):
        raw = "Sure, " + RAMBLY
        self.assertIsNone(vc.guard_refined(raw, "Sure, " + REFINED))

    def test_quote_block_is_rejected(self):
        self.assertEqual(vc.guard_refined(RAMBLY, "> " + REFINED), "quote block")
        self.assertEqual(vc.guard_refined(RAMBLY, '"' + REFINED + '"'), "quote block")

    def test_longer_than_raw_is_rejected(self):
        self.assertEqual(vc.guard_refined(RAMBLY, RAMBLY + " Indeed."), "not shorter")

    def test_under_30_percent_is_rejected(self):
        self.assertEqual(vc.guard_refined(RAMBLY, "Tidy my dictation."), "under 30%")

    def test_answer_is_rejected(self):
        answer = ("You could pipe each transcript through a language model "
                  "configured with a system prompt that removes disfluencies.")
        self.assertTrue(vc.guard_refined(RAMBLY, answer).endswith("new words"))

    def test_typed_is_one_line_with_straight_quotes(self):
        self.assertEqual(vc.typed("I\u2019d say\n\n\u201cyes\u201d"), "I'd say \"yes\"")


def answers(thinking, starts, repeats):
    return {"thinking_aloud": thinking, "false_starts": starts, "repeats_point": repeats}


class Decide(unittest.TestCase):
    def test_thinking_aloud_refines(self):
        self.assertEqual(vc.decide(answers(0.9, 0.1, 0.1)), "refine")

    def test_both_others_refine(self):
        self.assertEqual(vc.decide(answers(0.5, 0.8, 0.8)), "refine")

    def test_one_other_alone_is_plain(self):
        self.assertEqual(vc.decide(answers(0.5, 0.9, 0.2)), "plain")

    def test_unsettled_band_is_plain(self):
        self.assertEqual(vc.decide(answers(0.6, 0.65, 0.4)), "plain")
        self.assertEqual(vc.decide(answers(0.7, 0.7, 0.7)), "plain")

    def test_clear_no_is_plain(self):
        self.assertEqual(vc.decide(answers(0.1, 0.2, 0.1)), "plain")

    def test_failed_call_is_plain_and_no_answer(self):
        ask_jev, vc.ask_jev = vc.ask_jev, lambda take: (_ for _ in ()).throw(TimeoutError("slow"))
        try:
            verdict = vc.check(RAMBLY, "jev")
        finally:
            vc.ask_jev = ask_jev
        self.assertEqual(verdict["decision"], "plain")
        self.assertNotIn("answers", verdict)
        self.assertIn("TimeoutError", verdict["error"])


class RefineTake(unittest.TestCase):
    def setUp(self):
        self.saved = vc.ask, vc.ask_jev, vc.rewrite
        vc.ask = lambda text, context, vocab, agent=None: text

    def tearDown(self):
        vc.ask, vc.ask_jev, vc.rewrite = self.saved

    def test_refined_take_types_the_rewrite(self):
        vc.ask_jev = lambda take: answers(0.9, 0.9, 0.9)
        vc.rewrite = lambda take, vocab, model, timeout, agent=None: REFINED
        text, reason, record = vc.refine_take(RAMBLY, None, "", "jev")
        self.assertEqual((text, reason), (vc.typed(REFINED), None))
        self.assertEqual((record["cleaned"], record["guard"]), (RAMBLY, None))
        self.assertEqual(set(record["latency"]), {"clean", "check", "refine"})

    def test_guarded_out_rewrite_types_the_plain_cleanup_and_logs_why(self):
        vc.ask_jev = lambda take: answers(0.9, 0.9, 0.9)
        vc.rewrite = lambda take, vocab, model, timeout, agent=None: "Sure! " + REFINED
        text, reason, record = vc.refine_take(RAMBLY, None, "", "jev")
        self.assertEqual((text, reason), (RAMBLY, None))
        self.assertEqual((record["refined"], record["guard"]), ("Sure! " + REFINED, "preamble"))

    def test_plain_verdict_skips_the_rewrite(self):
        vc.ask_jev = lambda take: answers(0.2, 0.2, 0.2)
        vc.rewrite = None
        text, _, record = vc.refine_take(RAMBLY, None, "", "jev")
        self.assertEqual((text, record["refined"]), (RAMBLY, None))

    def test_marked_take_skips_the_check(self):
        vc.ask_jev = None
        vc.rewrite = lambda take, vocab, model, timeout, agent=None: REFINED
        text, _, record = vc.refine_take(RAMBLY, None, "", "jev", forced=True)
        self.assertEqual((text, record["verdict"]["checker"]), (vc.typed(REFINED), "bind"))


def made_up(words):
    return " ".join(["lorem"] * words)


class Budget(unittest.TestCase):
    def test_short_take_keeps_the_floor(self):
        self.assertEqual(vc.refine_budget(RAMBLY), 9.0)
        self.assertEqual(vc.refine_budget(made_up(165)), 9.0)

    def test_long_take_gets_room_over_the_measured_time(self):
        budget = vc.refine_budget(made_up(440))
        self.assertGreater(budget, 13.4 * 1.2)
        self.assertLess(budget, 20.0)

    def test_very_long_take_is_capped(self):
        self.assertEqual(vc.refine_budget(made_up(2000)), 20.0)


class SlowModel(BaseHTTPRequestHandler):
    """A stub model that answers nothing within a second."""

    def do_POST(self):
        time.sleep(1)

    def log_message(self, *args):
        pass


class RewriteBudget(unittest.TestCase):
    def setUp(self):
        self.saved = (vc.ask, vc.rewrite, vc.URL, vc.REFINE_BUDGET_MIN,
                      vc.REFINE_BUDGET_MAX)
        vc.ask = lambda text, context, vocab, agent=None: text + "."

    def tearDown(self):
        (vc.ask, vc.rewrite, vc.URL, vc.REFINE_BUDGET_MIN,
         vc.REFINE_BUDGET_MAX) = self.saved

    def test_rewrite_timeout_follows_the_budget(self):
        given = []

        def rewrite(take, vocab, model, timeout, agent=None):
            given.append(timeout)
            return REFINED

        vc.rewrite = rewrite
        for take in (RAMBLY, made_up(440), made_up(2000)):
            vc.refine_take(take, None, "", "jev", forced=True)
        for timeout, budget in zip(given, (9.0, 17.6, 20.0), strict=True):
            self.assertAlmostEqual(timeout, budget, delta=0.5)

    def test_running_out_types_the_plain_cleanup(self):
        server = ThreadingHTTPServer(("127.0.0.1", 0), SlowModel)
        self.addCleanup(server.server_close)
        self.addCleanup(server.shutdown)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        vc.URL = f"http://127.0.0.1:{server.server_port}/v1/chat/completions"
        vc.REFINE_BUDGET_MIN = vc.REFINE_BUDGET_MAX = 0.2
        text, reason, record = vc.refine_take(
            RAMBLY, None, "", "jev", forced=True)
        self.assertEqual((text, reason), (RAMBLY + ".", None))
        self.assertIsNone(record["refined"])
        self.assertIn("timed out", record["guard"])
        self.assertLess(record["latency"]["refine"], 0.9)


class Refining(unittest.TestCase):
    def setUp(self):
        self.runtime = tempfile.mkdtemp()
        self.calls = os.path.join(self.runtime, "jev-calls")
        # Run as a Python script, as the real jev is.
        self.jev = os.path.join(self.runtime, "jev")
        with open(self.jev, "w") as f:
            f.write(f"import time\nopen({self.calls!r}, 'a').write('called')\ntime.sleep(30)\n")

    def test_short_take_makes_no_jev_call_and_is_unchanged(self):
        got = run(RAW, self.runtime, dead_url(), VOXTYPE_REFINE="auto", VOXTYPE_JEV=self.jev)
        self.assertEqual((got.returncode, got.stdout), (1, RAW))
        self.assertFalse(os.path.exists(self.calls))

    def test_jev_unreachable_types_plain_within_the_jev_timeout(self):
        start = time.monotonic()
        got = run(RAMBLY, self.runtime, dead_url(), VOXTYPE_REFINE="auto", VOXTYPE_JEV=self.jev)
        self.assertLess(time.monotonic() - start, 2 + vc.JEV_TIMEOUT)
        self.assertEqual((got.returncode, got.stdout), (1, RAMBLY))
        self.assertTrue(os.path.exists(self.calls))
        with open(vc.REFINES) as f:
            record = json.loads(f.readlines()[-1])
        self.assertEqual(record["verdict"]["decision"], "plain")
        self.assertIn("error", record["verdict"])
        self.assertEqual(stat.S_IMODE(os.stat(vc.REFINES).st_mode), 0o600)

    def test_bind_mode_leaves_unmarked_long_takes_alone(self):
        got = run(RAMBLY, self.runtime, dead_url(), VOXTYPE_REFINE="bind", VOXTYPE_JEV=self.jev)
        self.assertEqual(got.stdout, RAMBLY)
        self.assertFalse(os.path.exists(self.calls))


# The check builds the package with a stand-in dms; these tests replace both tools.
class CopyAndReject(unittest.TestCase):
    def setUp(self):
        self.runtime = tempfile.mkdtemp()
        self.saved_runtime = os.environ.get("XDG_RUNTIME_DIR")
        os.environ["XDG_RUNTIME_DIR"] = self.runtime
        self.clip = os.path.join(self.runtime, "clipboard")
        self.toasts = os.path.join(self.runtime, "toasts")
        vc.WL_COPY = fake_tool(self.runtime, "wl-copy", f"cat > {self.clip}")
        vc.DMS = fake_tool(self.runtime, "dms", f'echo "$5" >> {self.toasts}')
        os.makedirs(vc.DICTATIONS, exist_ok=True)
        self.day = os.path.join(vc.DICTATIONS, "2026-12-08.jsonl")

    def tearDown(self):
        os.environ.pop("XDG_RUNTIME_DIR")
        if self.saved_runtime is not None:
            os.environ["XDG_RUNTIME_DIR"] = self.saved_runtime
        vc.WL_COPY, vc.DMS = WL_COPY, DMS

    def clipboard(self):
        with open(self.clip) as f:
            return f.read()

    def take(self, text):
        os.environ["VOXTYPE_OUTPUT_TEXT"] = text
        try:
            vc.copy()
        finally:
            del os.environ["VOXTYPE_OUTPUT_TEXT"]

    def refined_take(self):
        record = vc.log_refine({"text": RAMBLY, "cleaned": "cleaned raw", "refined": REFINED,
                                "guard": None, "output": vc.typed(REFINED)})
        vc.save_refine(record, vc.typed(REFINED))
        with open(self.day, "a") as f:
            f.write(json.dumps({"text": RAMBLY, "refine_id": record["id"]}) + "\n")
        os.utime(self.day, (1000, 1000))
        self.take(vc.typed(REFINED))
        return record["id"]

    def test_plain_take_copies_what_was_typed(self):
        self.take("typed text")
        self.assertEqual(self.clipboard(), "typed text")

    def test_refined_take_copies_the_cleaned_raw_and_toasts(self):
        self.refined_take()
        self.assertEqual(self.clipboard(), "cleaned raw")
        self.assertTrue(os.path.exists(self.toasts))

    def test_reject_marks_both_logs_and_restores_the_raw(self):
        self.refined_take()
        self.take("later")
        self.assertEqual(self.clipboard(), "later")
        # The take after a refined one is plain: reject has nothing to do.
        vc.reject()
        with open(vc.REFINES) as f:
            self.assertNotIn("rejected", [json.loads(line) for line in f][-1])

        refine_id = self.refined_take()
        vc.reject()
        self.assertEqual(self.clipboard(), "cleaned raw")
        with open(vc.REFINES) as f:
            record = [json.loads(line) for line in f][-1]
        self.assertEqual((record["id"], record.get("rejected")), (refine_id, True))
        with open(self.day) as f:
            self.assertTrue(json.loads(f.readlines()[-1])["rejected"])
        self.assertEqual(os.stat(self.day).st_mtime, 1000)
        self.assertEqual(stat.S_IMODE(os.stat(vc.REFINES).st_mode), 0o600)
        os.remove(self.clip)
        vc.reject()
        self.assertFalse(os.path.exists(self.clip))


# Agent context (HefKer/nixos-issues#360).
AGENT = "The agent's last reply:\nRename flake.nix's herdr input to herdr-src."


def entry(kind, content, **extra):
    return json.dumps({"type": kind, "message": {"content": content}, **extra})


class AgentContext(unittest.TestCase):
    def test_short_exchange_is_kept_whole(self):
        got = vc.agent_context("Where is it?", "In pkgs/voxtype-clean.")
        self.assertEqual(got, "The user's last message to the agent:\nWhere is it?\n"
                              "The agent's last reply:\nIn pkgs/voxtype-clean.")

    def test_cap_keeps_the_end_of_each(self):
        prompt, reply = "p" * 999 + "PROMPT_END", "r" * 5000 + "REPLY_END"
        got = vc.agent_context(prompt, reply)
        kept_prompt = got.split("\n")[1]
        kept_reply = got.split("\n")[3]
        self.assertEqual(len(kept_prompt), vc.PROMPT_SHARE)
        self.assertEqual(len(kept_prompt) + len(kept_reply), vc.AGENT_CAP)
        self.assertTrue(kept_prompt.startswith("…") and kept_prompt.endswith("PROMPT_END"))
        self.assertTrue(kept_reply.startswith("…") and kept_reply.endswith("REPLY_END"))

    def test_short_prompt_leaves_the_reply_the_rest(self):
        got = vc.agent_context("ok", "r" * 5000)
        self.assertEqual(len(got.split("\n")[3]), vc.AGENT_CAP - 2)

    def test_nothing_is_no_context(self):
        self.assertIsNone(vc.agent_context(None, "  "))

    def test_last_exchange_skips_tools_meta_and_sidechains(self):
        lines = [
            entry("user", "old prompt"),
            entry("assistant", [{"type": "text", "text": "old reply"}]),
            entry("user", "new prompt"),
            entry("assistant", [{"type": "text", "text": "Looking."},
                                {"type": "tool_use", "name": "Bash", "input": {}}]),
            entry("user", [{"type": "tool_result", "content": "secret output"}]),
            entry("user", "<task-notification>done</task-notification>"),
            entry("user", "reminder", isMeta=True),
            entry("assistant", [{"type": "text", "text": "sub"}], isSidechain=True),
            entry("assistant", [{"type": "thinking", "thinking": "hmm"},
                                {"type": "text", "text": "Found it."}]),
            "not json",
        ]
        self.assertEqual(vc.last_exchange(lines), ("new prompt", "Looking.\n\nFound it."))

    def test_prompt_not_yet_answered_keeps_the_reply_before(self):
        lines = [entry("user", "one"), entry("assistant", [{"type": "text", "text": "answer"}]),
                 entry("user", [{"type": "text", "text": "two"}])]
        self.assertEqual(vc.last_exchange(lines), ("two", "answer"))


def pane(pane_id, tab, focused=False, agent=None, label=""):
    found = {"pane_id": pane_id, "tab_id": tab, "focused": focused, "label": label}
    if agent:
        found["agent"] = agent
    return found


class Focus(unittest.TestCase):
    def test_focused_claude_pane(self):
        panes = [pane("w:p1", "w:t1", agent="claude"), pane("w:p2", "w:t2", True, "claude")]
        self.assertEqual(vc.agent_pane(panes)["pane_id"], "w:p2")

    def test_prompt_pane_gives_its_tabs_claude(self):
        panes = [pane("w:p1", "w:t1", agent="claude"), pane("w:p2", "w:t2", agent="claude"),
                 pane("w:p3", "w:t2", True, label="prompt")]
        self.assertEqual(vc.agent_pane(panes)["pane_id"], "w:p2")

    def test_other_panes_give_none(self):
        self.assertIsNone(vc.agent_pane([pane("w:p1", "w:t1", agent="claude"),
                                         pane("w:p2", "w:t1", True, label="nvim")]))
        self.assertIsNone(vc.agent_pane([pane("w:p1", "w:t1", True, agent="codex")]))
        self.assertIsNone(vc.agent_pane([pane("w:p1", "w:t1", agent="claude"),
                                         pane("w:p2", "w:t1", agent="claude"),
                                         pane("w:p3", "w:t1", True, label="prompt")]))

    def test_herdr_client_socket(self):
        sock = vc.herdr_socket
        self.assertEqual(sock(["/nix/store/x/bin/herdr", "--session", "work"], {}, "/c"),
                         "/c/herdr/sessions/work/herdr.sock")
        self.assertEqual(sock(["herdr", "session", "attach", "work"], {}, "/c"),
                         "/c/herdr/sessions/work/herdr.sock")
        self.assertEqual(sock(["herdr"], {}, "/c"), "/c/herdr/herdr.sock")
        self.assertEqual(sock(["herdr"], {"HERDR_SESSION": "config"}, "/c"),
                         "/c/herdr/sessions/config/herdr.sock")
        self.assertIsNone(sock(["herdr", "server"], {}, "/c"))
        self.assertIsNone(sock(["fish"], {}, "/c"))

    def test_session_needs_pane_socket_and_live_start(self):
        env = {"HERDR_PANE_ID": "w:p2", "HERDR_SOCKET_PATH": "/s/config"}
        procs = {"10": {"env": env, "start": "500"},
                 "11": {"env": dict(env, HERDR_SOCKET_PATH="/s/work"), "start": "600"},
                 "12": {"env": env, "start": "700"}}
        records = [("10", {"sessionId": "old", "procStart": "500", "startedAt": 1}),
                   ("11", {"sessionId": "other-server", "procStart": "600", "startedAt": 9}),
                   ("12", {"sessionId": "reused-pid", "procStart": "699", "startedAt": 9}),
                   ("13", {"sessionId": "dead", "procStart": "1", "startedAt": 9})]
        self.assertEqual(vc.choose_session(records, procs, "w:p2", "/s/config"), "old")
        records.append(("12", {"sessionId": "new", "procStart": 700, "startedAt": 5}))
        self.assertEqual(vc.choose_session(records, procs, "w:p2", "/s/config"), "new")


class FakeNiri:
    """A niri IPC socket answering FocusedWindow with window."""

    def __init__(self, directory, window):
        self.path = os.path.join(directory, "niri.sock")
        self.server = socket.socket(socket.AF_UNIX)
        self.server.bind(self.path)
        self.server.listen()
        reply = json.dumps({"Ok": {"FocusedWindow": window}}).encode() + b"\n"

        def serve():
            conn, _ = self.server.accept()
            self.server.close()
            with conn:
                conn.recv(1024)
                conn.sendall(reply)

        threading.Thread(target=serve, daemon=True).start()


class FocusedTty(unittest.TestCase):
    def setUp(self):
        self.runtime = tempfile.mkdtemp()
        self.saved = {k: os.environ.get(k) for k in ("XDG_RUNTIME_DIR", "NIRI_SOCKET")}
        os.environ["XDG_RUNTIME_DIR"] = self.runtime
        self.wezterm = vc.WEZTERM

    def tearDown(self):
        for k, v in self.saved.items():
            os.environ.pop(k, None)
            if v is not None:
                os.environ[k] = v
        vc.WEZTERM = self.wezterm

    def test_no_focused_window_has_no_tty(self):
        niri = FakeNiri(self.runtime, None)
        os.environ["NIRI_SOCKET"] = niri.path
        self.assertIsNone(vc.focused_tty(1))

    def test_browser_has_no_tty(self):
        niri = FakeNiri(self.runtime, {"app_id": "org.qutebrowser.qutebrowser", "pid": 42})
        os.environ["NIRI_SOCKET"] = niri.path
        self.assertIsNone(vc.focused_tty(1))

    def test_wezterm_window_gives_its_focused_panes_tty(self):
        niri = FakeNiri(self.runtime, {"app_id": "org.wezfurlong.wezterm", "pid": 42})
        os.environ["NIRI_SOCKET"] = niri.path
        os.makedirs(os.path.join(self.runtime, "wezterm"))
        open(os.path.join(self.runtime, "wezterm", "gui-sock-42"), "w").close()
        clients = json.dumps([{"pid": 42, "focused_pane_id": 3}])
        panes = json.dumps([{"pane_id": 1, "tty_name": "/dev/pts/1"},
                            {"pane_id": 3, "tty_name": "/dev/pts/7"}])
        vc.WEZTERM = fake_tool(self.runtime, "fake-wezterm", (
            f'[ "$WEZTERM_UNIX_SOCKET" = {self.runtime}/wezterm/gui-sock-42 ] || exit 1\n'
            f"case $3 in list-clients) echo '{clients}' ;; list) echo '{panes}' ;; esac"))
        self.assertEqual(vc.focused_tty(1), "/dev/pts/7")


class Gather(unittest.TestCase):
    def setUp(self):
        self.lookup = vc.lookup_agent_context

    def tearDown(self):
        vc.lookup_agent_context = self.lookup

    def test_found_context_and_its_log(self):
        vc.lookup_agent_context = lambda timeout: AGENT
        context, log = vc.gather_agent_context()
        self.assertEqual((context, log["chars"]), (AGENT, len(AGENT)))
        self.assertNotIn("error", log)

    def test_failed_lookup_is_no_context(self):
        vc.lookup_agent_context = lambda timeout: (_ for _ in ()).throw(OSError("gone"))
        self.assertEqual(vc.gather_agent_context()[0], None)
        self.assertEqual(vc.gather_agent_context()[1]["error"], "OSError")

    def test_slow_lookup_is_dropped_at_the_deadline(self):
        vc.lookup_agent_context = lambda timeout: time.sleep(2) or AGENT
        start = time.monotonic()
        context, log = vc.gather_agent_context(0.2)
        self.assertLess(time.monotonic() - start, 0.5)
        self.assertEqual((context, log["chars"], log["error"]), (None, 0, "timeout"))


class AgentRequests(unittest.TestCase):
    def setUp(self):
        self.saved = vc.chat, vc.ask_jev, vc.rewrite, vc.ask
        self.bodies = []
        vc.chat = lambda body, timeout: self.bodies.append(body) or body["messages"][-1]["content"]

    def tearDown(self):
        vc.chat, vc.ask_jev, vc.rewrite, vc.ask = self.saved

    def test_no_agent_context_is_the_old_request(self):
        vc.clean(RAW, "previous", "NixOS")
        vc.clean(RAW, "previous", "NixOS", None)
        self.assertEqual(self.bodies[0], self.bodies[1])
        self.assertNotIn("coding agent", self.bodies[0]["messages"][0]["content"])

    def test_cleanup_and_rewrite_get_the_context(self):
        vc.clean(RAW, None, "NixOS", AGENT)
        vc.rewrite(RAMBLY, "NixOS", "coder", 1, AGENT)
        for body in self.bodies:
            self.assertTrue(body["messages"][0]["content"].endswith(vc.AGENT_FRAME + AGENT))
            self.assertNotIn(AGENT, body["messages"][1]["content"])

    def test_refine_mode_gives_the_rewrite_alone_the_context(self):
        vc.ask_jev = lambda take: answers(0.9, 0.9, 0.9)
        vc.refine_take(RAMBLY, None, "", "jev", agent=AGENT)
        by_model = {body["model"]: body["messages"][0]["content"] for body in self.bodies}
        self.assertNotIn(AGENT, by_model[vc.MODEL])
        self.assertIn(AGENT, by_model[vc.REFINE_MODEL])

    def test_rewrite_pulling_words_from_the_context_is_guarded_out(self):
        vc.ask_jev = lambda take: answers(0.9, 0.9, 0.9)
        vc.rewrite = lambda take, vocab, model, timeout, agent=None: (
            "Rename flake.nix's herdr input to herdr-src, since I mean dictation should tidy.")
        text, _, record = vc.refine_take(RAMBLY, None, "", "jev", agent=AGENT)
        self.assertEqual(text, RAMBLY)
        self.assertTrue(record["guard"].endswith("new words"))

    def test_jev_never_gets_the_context(self):
        self.assertEqual(vc.jev_request(RAMBLY), {"state": {"about": vc.CHECK_STATE, "take": RAMBLY},
                                                  "questions": vc.NOULS})
        runtime = tempfile.mkdtemp()
        sent = os.path.join(runtime, "sent")
        jev = os.path.join(runtime, "jev")
        with open(jev, "w") as f:
            f.write(f"import sys\nopen({sent!r}, 'w').write(sys.stdin.read())\nsys.exit(1)\n")
        vc.ask_jev = self.saved[1]
        saved = os.environ.get("VOXTYPE_JEV")
        os.environ["VOXTYPE_JEV"] = jev
        try:
            vc.refine_take(RAMBLY, None, "", "jev", agent=AGENT)
        finally:
            os.environ.pop("VOXTYPE_JEV")
            if saved is not None:
                os.environ["VOXTYPE_JEV"] = saved
        with open(sent) as f:
            request = f.read()
        self.assertIn("tidy that up", request)
        self.assertNotIn("herdr-src", request)


class AgentCommand(unittest.TestCase):
    def test_failed_lookup_types_plain_and_logs_it(self):
        runtime = tempfile.mkdtemp()
        start = time.monotonic()
        got = run(RAW, runtime, dead_url(), VOXTYPE_AGENT_CONTEXT="on",
                  NIRI_SOCKET=os.path.join(runtime, "gone"))
        self.assertLess(time.monotonic() - start, 2 + vc.AGENT_DEADLINE)
        self.assertEqual((got.returncode, got.stdout), (1, RAW))
        with open(os.path.join(runtime, "voxtype-clean", "agent-context.json")) as f:
            log = json.load(f)
        self.assertEqual((log["chars"], log["error"]), (0, "FileNotFoundError"))

    def test_off_and_unrefined_takes_look_nothing_up(self):
        for setting in ({}, {"VOXTYPE_AGENT_CONTEXT": "refine"}):
            runtime = tempfile.mkdtemp()
            run(RAW, runtime, dead_url(), **setting)
            self.assertFalse(os.path.exists(os.path.join(runtime, "voxtype-clean")))


if __name__ == "__main__":
    unittest.main()
