"""Unit tests for voxtype-clean's guard, fallbacks and spoken-command skip."""

import importlib.util
import os
import socket
import subprocess
import sys
import tempfile
import time
import unittest

SCRIPT = sys.argv.pop(1)
spec = importlib.util.spec_from_file_location("voxtype_clean", SCRIPT)
vc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vc)

RAW = "I opened Western and split the pains, then committed the change to the report"


def dead_url():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        port = s.getsockname()[1]
    return f"http://127.0.0.1:{port}/v1/chat/completions"


def run(stdin, runtime, url):
    env = dict(os.environ, XDG_RUNTIME_DIR=runtime, XDG_CONFIG_HOME=runtime, VOXTYPE_CLEAN_URL=url)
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


if __name__ == "__main__":
    unittest.main()
