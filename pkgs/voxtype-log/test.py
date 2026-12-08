"""Unit tests for voxtype-log's journal parsing and its take-audio and post-process pairing."""

import glob
import importlib.util
import json
import os
import sys
import tempfile
import unittest

os.environ["XDG_STATE_HOME"] = tempfile.mkdtemp()
os.environ["XDG_RUNTIME_DIR"] = tempfile.mkdtemp()
spec = importlib.util.spec_from_file_location("voxtype_log", sys.argv.pop(1))
vl = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vl)

TAKE = "/s/voxtype/takes/2026-12-05T101010.123.wav"
usec = 1764950000000000


def rec(message):
    global usec
    usec += 1000000
    return {"MESSAGE": message, "__REALTIME_TIMESTAMP": str(usec), "__CURSOR": str(usec)}


def entries():
    lines = []
    for path in sorted(glob.glob(os.path.join(vl.LOG_DIR, "*.jsonl"))):
        with open(path) as f:
            lines += [json.loads(line) for line in f]
    return lines


class Record(unittest.TestCase):
    def setUp(self):
        for path in glob.glob(os.path.join(vl.LOG_DIR, "*.jsonl")):
            os.remove(path)
        vl.pending_audio = None
        vl.pending = None

    def test_text_unescaped_and_ansi_stripped(self):
        self.assertTrue(vl.record(rec('2026 \x1b[32m INFO\x1b[0m Transcribed: "say \\"hi\\"\\n"')))
        vl.flush()
        self.assertEqual(entries(), [{"time": entries()[0]["time"], "text": 'say "hi"\n'}])

    def test_take_audio_pairs_with_the_next_take_only(self):
        self.assertFalse(vl.record(rec(f'2026  INFO Take audio: "{TAKE}"')))
        vl.record(rec('2026  INFO Transcribed: "one"'))
        vl.record(rec('2026  INFO Transcribed: "two"'))
        vl.flush()
        got = entries()
        self.assertEqual(got[0]["audio"], TAKE)
        self.assertNotIn("audio", got[1])

    def test_unparsed_take_drops_its_audio(self):
        vl.record(rec(f'2026  INFO Take audio: "{TAKE}"'))
        self.assertFalse(vl.record(rec("2026  INFO Transcribed: unquoted")))
        vl.record(rec('2026  INFO Transcribed: "next"'))
        vl.flush()
        self.assertNotIn("audio", entries()[0])

    def test_post_processed_result_is_the_cleaned_field(self):
        vl.record(rec('2026  INFO Transcribed: "their fine"'))
        vl.record(rec("2026  INFO Post-processing, has_context: false"))
        vl.record(rec("2026  WARN Post-process command failed: exit 1"))
        vl.record(rec("2026  INFO Post-processed: changed: true"))
        self.assertEqual(entries(), [])
        vl.record(rec('2026  INFO Post-processed result: "There, fine."'))
        got = entries()
        self.assertEqual((got[0]["text"], got[0]["cleaned"]), ("their fine", "There, fine."))
        with open(vl.CURSOR) as f:
            self.assertEqual(f.read(), str(usec))

    def test_take_without_post_processing_is_written_at_its_next_line(self):
        vl.record(rec('2026  INFO Transcribed: "plain"'))
        vl.record(rec("2026  INFO Typed 5 characters"))
        self.assertEqual([(e["text"], "cleaned" in e) for e in entries()], [("plain", False)])

    def test_result_never_logged_is_written_at_the_next_take(self):
        vl.record(rec('2026  INFO Transcribed: "one"'))
        vl.record(rec("2026  INFO Post-processing, has_context: false"))
        vl.record(rec("2026  INFO Post-processed: changed: false"))
        vl.record(rec(f'2026  INFO Take audio: "{TAKE}"'))
        vl.record(rec('2026  INFO Transcribed: "two"'))
        vl.flush()
        got = entries()
        self.assertEqual([e["text"] for e in got], ["one", "two"])
        self.assertNotIn("cleaned", got[0])
        self.assertEqual(got[1]["audio"], TAKE)

    def test_refined_take_gains_its_refine_record(self):
        when = vl.datetime.datetime.fromtimestamp((usec + 1000000) / 1e6).astimezone()
        record = {"time": when.isoformat(timespec="seconds"), "id": "abc", "text": "raw",
                  "cleaned": "Raw.", "refined": "Tidy.", "guard": None, "verdict": {"decision": "refine"},
                  "model": "utility", "prompt": "refine-v1", "latency": {"refine": 1.0}, "output": "Tidy."}
        with open(vl.REFINES, "w") as f:
            f.write("half a line\n" + json.dumps(record) + "\n")
        vl.record(rec('2026  INFO Transcribed: "raw"'))
        vl.record(rec("2026  INFO Post-processing, has_context: false"))
        vl.record(rec('2026  INFO Post-processed result: "Tidy."'))
        vl.record(rec('2026  INFO Transcribed: "other"'))
        vl.record(rec("2026  INFO Post-processing, has_context: false"))
        vl.record(rec('2026  INFO Post-processed result: "Other."'))
        got = entries()
        self.assertEqual((got[0]["refine_id"], got[0]["refined"], got[0]["guard"]), ("abc", "Tidy.", None))
        self.assertEqual(got[0]["cleaned"], "Raw.")
        self.assertNotIn("output", got[0])
        self.assertNotIn("refine_id", got[1])
        os.remove(vl.REFINES)

    def test_take_gains_the_agent_context_lookup_it_finished_after(self):
        os.makedirs(os.path.dirname(vl.AGENT_LOG), exist_ok=True)
        with open(vl.AGENT_LOG, "w") as f:
            json.dump({"time": (usec + 1000000) / 1e6 + 2.5, "chars": 812, "ms": 41}, f)
        vl.record(rec('2026  INFO Transcribed: "with context"'))
        vl.record(rec("2026  INFO Post-processing, has_context: false"))
        vl.record(rec('2026  INFO Post-processed result: "With context."'))
        # The next take finds only the earlier lookup: it gains nothing.
        vl.record(rec('2026  INFO Transcribed: "later"'))
        vl.flush()
        got = entries()
        self.assertEqual(got[0]["agent_context"], {"chars": 812, "ms": 41})
        self.assertNotIn("agent_context", got[1])
        os.remove(vl.AGENT_LOG)


if __name__ == "__main__":
    unittest.main()
