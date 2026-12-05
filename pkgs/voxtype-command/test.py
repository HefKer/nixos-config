"""Unit tests for voxtype-command's phrase matching."""

import importlib.util
import os
import sys
import tempfile
import unittest

spec = importlib.util.spec_from_file_location("voxtype_command", sys.argv.pop(1))
vc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vc)

COMMANDS = {"memesave": "meme-add"}


class Match(unittest.TestCase):
    def test_spellings_of_the_phrase_match(self):
        for heard in ["Meme save.", "meme-save", "memesave", " MEME SAVE! "]:
            self.assertEqual(vc.match(heard, COMMANDS), "meme-add", heard)

    def test_one_letter_mishearings_match(self):
        for heard in ["Mean save.", "memsave", "meme saves", "meme safe"]:
            self.assertEqual(vc.match(heard, COMMANDS), "meme-add", heard)

    def test_unrelated_or_empty_text_does_not_match(self):
        for heard in ["Hello world.", "save", "meme", "", "..."]:
            self.assertIsNone(vc.match(heard, COMMANDS), heard)

    def test_phrase_keys_are_normalized_too(self):
        self.assertEqual(vc.match("memesave", {"Meme save": "meme-add"}), "meme-add")

    def test_short_phrases_must_match_exactly(self):
        self.assertEqual(vc.match("Go.", {"go": "x"}), "x")
        self.assertIsNone(vc.match("so", {"go": "x"}))

    def test_closest_phrase_wins(self):
        commands = {"memesave": "a", "memesavx": "b"}
        self.assertEqual(vc.match("memesave", commands), "a")

    def test_a_tie_is_no_match(self):
        self.assertIsNone(vc.match("memesave", {"memesavea": "a", "memesaveb": "b"}))

    def test_a_tie_between_spellings_of_one_command_still_matches(self):
        self.assertEqual(vc.match("memesave", {"memesavea": "a", "Meme save b": "a"}), "a")


class Load(unittest.TestCase):
    def test_string_entries_are_read(self):
        with tempfile.NamedTemporaryFile("w", suffix=".toml", delete=False) as f:
            f.write('memesave = "meme-add"\n"meme pick" = "meme-pick"\n[section]\nx = "y"\n')
        try:
            self.assertEqual(vc.load_commands(f.name),
                             {"memesave": "meme-add", "meme pick": "meme-pick"})
        finally:
            os.unlink(f.name)


if __name__ == "__main__":
    unittest.main()
