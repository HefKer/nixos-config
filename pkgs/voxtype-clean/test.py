"""Unit tests for voxtype-clean's guards, fallbacks, spoken-command skip and refining."""

import importlib.util
import json
import os
import stat
import socket
import subprocess
import sys
import tempfile
import time
import unittest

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
        ask, vc.ask = vc.ask, lambda text, context, vocab: "Sure! Here is the corrected text."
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
        vc.ask = lambda text, context, vocab: text

    def tearDown(self):
        vc.ask, vc.ask_jev, vc.rewrite = self.saved

    def test_refined_take_types_the_rewrite(self):
        vc.ask_jev = lambda take: answers(0.9, 0.9, 0.9)
        vc.rewrite = lambda take, vocab, model, timeout: REFINED
        text, reason, record = vc.refine_take(RAMBLY, None, "", "jev")
        self.assertEqual((text, reason), (vc.typed(REFINED), None))
        self.assertEqual((record["cleaned"], record["guard"]), (RAMBLY, None))
        self.assertEqual(set(record["latency"]), {"clean", "check", "refine"})

    def test_guarded_out_rewrite_types_the_plain_cleanup_and_logs_why(self):
        vc.ask_jev = lambda take: answers(0.9, 0.9, 0.9)
        vc.rewrite = lambda take, vocab, model, timeout: "Sure! " + REFINED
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
        vc.rewrite = lambda take, vocab, model, timeout: REFINED
        text, _, record = vc.refine_take(RAMBLY, None, "", "jev", forced=True)
        self.assertEqual((text, record["verdict"]["checker"]), (vc.typed(REFINED), "bind"))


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


if __name__ == "__main__":
    unittest.main()
