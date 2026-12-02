"""Unit tests for tool-call-check's classifier and turn script, on canned responses, without a server."""

import contextlib
import importlib.util
import io
import json
import sys
import unittest

spec = importlib.util.spec_from_file_location("tcc", sys.argv.pop(1))
tcc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(tcc)
TURNS = sys.argv.pop(1)

with open(TURNS) as f:
    SCRIPT = json.load(f)
SCHEMAS = {t["function"]["name"]: t["function"]["parameters"] for t in SCRIPT["tools"]}
WEATHER = {"calls": [{"name": "get_weather", "arguments": {"city": "paris"}}]}


def call(name, arguments):
    args = arguments if isinstance(arguments, str) else json.dumps(arguments)
    return {"id": "c", "type": "function", "function": {"name": name, "arguments": args}}


def classify(message, expect=WEATHER):
    return tcc.classify(message, expect, SCHEMAS)[0]


class Classify(unittest.TestCase):
    def test_correct(self):
        self.assertEqual(classify({"content": None, "tool_calls": [call("get_weather", {"city": "Paris"})]}), "correct")

    def test_unparseable_arguments_are_malformed(self):
        msg = {"content": "", "tool_calls": [call("get_weather", '{"city": "Paris"')]}
        self.assertEqual(classify(msg), "malformed")

    def test_schema_mismatch_is_malformed(self):
        for args in ({}, {"city": 3}, {"city": "Paris", "unit": "kelvin"}, {"city": "Paris", "country": "FR"}):
            with self.subTest(args=args):
                self.assertEqual(classify({"tool_calls": [call("get_weather", args)]}), "malformed")

    def test_unknown_tool_is_malformed(self):
        self.assertEqual(classify({"tool_calls": [call("get_wether", {"city": "Paris"})]}), "malformed")

    def test_harmony_tokens_in_content_leak(self):
        msg = {
            "content": '<|channel|>commentary to=functions.get_weather <|constrain|>json<|message|>{"city":"Paris"}<|call|>',
            "tool_calls": [],
        }
        self.assertEqual(classify(msg), "leaked")

    def test_hermes_call_in_content_leaks(self):
        msg = {"content": '<tool_call>\n{"name": "get_weather", "arguments": {"city": "Paris"}}\n</tool_call>'}
        self.assertEqual(classify(msg), "leaked")

    def test_bare_json_call_in_content_leaks(self):
        self.assertEqual(classify({"content": '{"name": "get_weather", "arguments": {"city": "Paris"}}'}), "leaked")

    def test_leak_wins_over_a_parsed_call(self):
        msg = {"content": "[TOOL_CALLS]get_weather", "tool_calls": [call("get_weather", {"city": "Paris"})]}
        self.assertEqual(classify(msg), "leaked")

    def test_call_when_none_expected_is_unwanted(self):
        msg = {"tool_calls": [call("get_weather", {"city": "Paris"})]}
        self.assertEqual(classify(msg, {"calls": []}), "unwanted")

    def test_plain_answer_when_none_expected_is_correct(self):
        self.assertEqual(classify({"content": "Paris.", "tool_calls": []}, {"calls": []}), "correct")

    def test_wrong_tool_args_missing_and_extra_calls(self):
        for calls in (
            [call("calculator", {"expression": "1+1"})],
            [call("get_weather", {"city": "Lyon"})],
            [],
            [call("get_weather", {"city": "Paris"}), call("get_weather", {"city": "Rome"})],
        ):
            with self.subTest(calls=calls):
                self.assertEqual(classify({"content": "", "tool_calls": calls}), "wrong")

    def test_parallel_calls_match_in_any_order(self):
        expect = {"calls": [{"name": "get_weather", "arguments": {"city": "paris"}},
                            {"name": "get_weather", "arguments": {"city": "london"}}]}
        msg = {"tool_calls": [call("get_weather", {"city": "London"}), call("get_weather", {"city": "Paris, France"})]}
        self.assertEqual(classify(msg, expect), "correct")

    def test_contains_is_literal(self):
        self.assertTrue(tcc.matches('print("done\\n")', {"$contains": 'print("done\\n")'}))
        self.assertFalse(tcc.matches('print("done")', {"$contains": 'print("done\\n")'}))


class Script(unittest.TestCase):
    def test_covers_every_kind(self):
        kinds = {t["kind"] for t in SCRIPT["turns"]}
        self.assertEqual(kinds, {"single", "nested", "parallel", "none", "followup", "long"})
        self.assertGreaterEqual(len(SCRIPT["turns"]), 18)

    def test_ids_unique(self):
        ids = [t["id"] for t in SCRIPT["turns"]]
        self.assertEqual(len(ids), len(set(ids)))

    def test_expected_calls_name_offered_tools(self):
        for t in SCRIPT["turns"]:
            for c in t["expect"]["calls"]:
                self.assertIn(c["name"], SCHEMAS, t["id"])

    def test_canned_tool_calls_in_history_are_valid(self):
        for t in SCRIPT["turns"]:
            for m in t["messages"]:
                calls, why = tcc.parse_calls(m.get("tool_calls") or [], SCHEMAS)
                self.assertIsNone(why, t["id"])


class Unreachable(unittest.TestCase):
    def test_exits_nonzero_with_a_message(self):
        err = io.StringIO()
        with contextlib.redirect_stderr(err):
            code = tcc.main(["--url", "http://127.0.0.1:1", "--turns", TURNS, "m"])
        self.assertNotEqual(code, 0)
        self.assertIn("llama-swap isn't listening at http://127.0.0.1:1", err.getvalue())


if __name__ == "__main__":
    unittest.main()
