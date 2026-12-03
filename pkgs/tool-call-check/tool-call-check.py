"""Run a fixed script of tool-calling turns against llama-swap models and count how each turn went."""

import argparse
import json
import os
import re
import sys
import urllib.error
import urllib.request

CLASSES = ["correct", "wrong", "malformed", "leaked", "unwanted", "error"]

# Call syntax that belongs in tool_calls: Harmony channel tokens (gpt-oss), Qwen/Hermes, Mistral/Devstral, Gemma, Llama, LFM.
LEAK_MARKERS = [
    "<|channel|>",
    "<|message|>",
    "<|start|>",
    "<|call|>",
    "<|constrain|>",
    "to=functions.",
    "<tool_call>",
    "</tool_call>",
    "[TOOL_CALLS]",
    "<function=",
    "<|tool_call>",
    "<tool_call|>",
    "<start_function_call>",
    "<|python_tag|>",
    "<|tool_call_start|>",
]


def leaked(content, tool_names):
    if not content:
        return False
    if any(m in content for m in LEAK_MARKERS):
        return True
    names = "|".join(re.escape(n) for n in tool_names)
    return bool(re.search(r'"name"\s*:\s*"(%s)"' % names, content))


def schema_errors(value, schema, path="$"):
    """The subset of JSON Schema the tools use: type, properties, required, items, enum, additionalProperties."""
    t = schema.get("type")
    checks = {
        "object": lambda v: isinstance(v, dict),
        "array": lambda v: isinstance(v, list),
        "string": lambda v: isinstance(v, str),
        "integer": lambda v: isinstance(v, int) and not isinstance(v, bool),
        "number": lambda v: isinstance(v, (int, float)) and not isinstance(v, bool),
        "boolean": lambda v: isinstance(v, bool),
    }
    if t and not checks[t](value):
        return [f"{path}: expected {t}"]
    errors = []
    if "enum" in schema and value not in schema["enum"]:
        errors.append(f"{path}: {value!r} not in {schema['enum']}")
    if t == "object":
        props = schema.get("properties", {})
        errors += [f"{path}.{k}: missing" for k in schema.get("required", []) if k not in value]
        for k, v in value.items():
            if k in props:
                errors += schema_errors(v, props[k], f"{path}.{k}")
            elif schema.get("additionalProperties") is False:
                errors.append(f"{path}.{k}: not in schema")
    if t == "array" and "items" in schema:
        for i, v in enumerate(value):
            errors += schema_errors(v, schema["items"], f"{path}[{i}]")
    return errors


def matches(actual, expected):
    """A string expects a case-insensitive regex match, {"$contains": s} a literal substring, a dict a subset, a list each item in order."""
    if isinstance(expected, dict) and "$contains" in expected:
        return isinstance(actual, str) and expected["$contains"] in actual
    if isinstance(expected, str):
        return isinstance(actual, str) and re.search(expected, actual, re.I) is not None
    if isinstance(expected, dict):
        return isinstance(actual, dict) and all(k in actual and matches(actual[k], v) for k, v in expected.items())
    if isinstance(expected, list):
        return isinstance(actual, list) and len(actual) == len(expected) and all(map(matches, actual, expected))
    return actual == expected


def tool_schemas(script):
    return {t["function"]["name"]: t["function"]["parameters"] for t in script["tools"]}


def parse_calls(tool_calls, schemas):
    """Each call as (name, arguments), or a reason the calls are malformed; an unknown tool is left for matching to call wrong."""
    calls = []
    for c in tool_calls:
        fn = c.get("function") or {}
        name = fn.get("name")
        args = fn.get("arguments")
        if isinstance(args, str):
            try:
                args = json.loads(args) if args.strip() else {}
            except json.JSONDecodeError as e:
                return None, f"{name}: arguments aren't JSON ({e})"
        errors = schema_errors(args, schemas[name]) if name in schemas else []
        if errors:
            return None, f"{name}: " + "; ".join(errors)
        calls.append((name, args))
    return calls, None


def classify(message, expect, schemas):
    """The class of one assistant message against a turn's expectation, and why."""
    content = message.get("content")
    if leaked(content, list(schemas)):
        return "leaked", f"call syntax in content: {content[:200]!r}"
    calls, why = parse_calls(message.get("tool_calls") or [], schemas)
    if why:
        return "malformed", why
    wanted = expect.get("calls", [])
    if not wanted:
        return ("unwanted", f"called {[n for n, _ in calls]}") if calls else ("correct", "")
    unmatched = list(calls)
    for w in wanted:
        hit = next((c for c in unmatched if c[0] == w["name"] and matches(c[1], w.get("arguments", {}))), None)
        if hit is None:
            return "wrong", f"no call matching {w['name']} {json.dumps(w.get('arguments', {}))}; got {json.dumps(calls)}"
        unmatched.remove(hit)
    if unmatched:
        return "wrong", f"extra calls {json.dumps(unmatched)}"
    return "correct", ""


class Unreachable(Exception):
    pass


class Client:
    def __init__(self, url, timeout):
        self.url = url.rstrip("/")
        self.timeout = timeout

    def request(self, path, body=None, timeout=None):
        data = json.dumps(body).encode() if body is not None else None
        req = urllib.request.Request(self.url + path, data=data, headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(req, timeout=timeout or self.timeout) as r:
            return json.load(r)

    def ping(self):
        try:
            return self.request("/v1/models", timeout=5)
        except (urllib.error.URLError, OSError) as e:
            raise Unreachable(f"llama-swap isn't listening at {self.url}: {getattr(e, 'reason', e)}") from e

    def build_info(self, model):
        try:
            return self.request(f"/upstream/{model}/props", timeout=30).get("build_info")
        except (urllib.error.URLError, OSError, ValueError):
            return None


def run_model(client, model, script, seed, log):
    tools = script["tools"]
    schemas = tool_schemas(script)
    counts = dict.fromkeys(CLASSES, 0)
    fingerprint = None
    for turn in script["turns"]:
        body = {
            "model": model,
            "messages": turn["messages"],
            "tools": tools,
            "temperature": 0,
            "seed": seed,
            "parallel_tool_calls": True,
            "max_tokens": script["max_tokens"],
        }
        try:
            resp = client.request("/v1/chat/completions", body)
            fingerprint = resp.get("system_fingerprint") or fingerprint
            cls, why = classify(resp["choices"][0]["message"], turn["expect"], schemas)
        except urllib.error.HTTPError as e:
            cls, why = "error", f"HTTP {e.code}: {e.read()[:200]!r}"
        except (urllib.error.URLError, OSError, ValueError, KeyError, IndexError) as e:
            cls, why = "error", str(e)
        counts[cls] += 1
        log(f"{model}\t{turn['id']}\t{cls}\t{why}")
    return counts, client.build_info(model) or fingerprint or "unknown"


def table(rows):
    header = ["model", *CLASSES, "llama.cpp"]
    lines = [header] + [[m, *(str(c[k]) for k in CLASSES), v] for m, c, v in rows]
    widths = [max(len(r[i]) for r in lines) for i in range(len(header))]
    return "\n".join("  ".join(cell.ljust(w) for cell, w in zip(r, widths)).rstrip() for r in lines)


def main(argv=None):
    p = argparse.ArgumentParser(prog="tool-call-check", description=__doc__)
    p.add_argument("models", nargs="*", help="models to run (default: every chat model llama-swap serves)")
    p.add_argument("--url", default=os.environ.get("TOOL_CALL_CHECK_URL"), help="llama-swap base URL")
    p.add_argument("--turns", default=os.environ.get("TOOL_CALL_CHECK_TURNS"), help="turn script (JSON)")
    p.add_argument("--timeout", type=float, default=600, help="seconds per request; a cold model load takes minutes")
    p.add_argument("--seed", type=int, default=42)
    p.add_argument("-v", "--verbose", action="store_true", help="print each turn's class and reason to stderr")
    a = p.parse_args(argv)
    models = a.models or os.environ.get("TOOL_CALL_CHECK_MODELS", "").split()
    if not a.url or not a.turns or not models:
        p.error("needs --url, --turns and at least one model")
    with open(a.turns) as f:
        script = json.load(f)
    client = Client(a.url, a.timeout)
    try:
        client.ping()
    except Unreachable as e:
        print(f"tool-call-check: {e}", file=sys.stderr)
        return 2
    log = (lambda s: print(s, file=sys.stderr, flush=True)) if a.verbose else (lambda s: None)
    rows = [(m, *run_model(client, m, script, a.seed, log)) for m in models]
    print(table(rows))
    return 0


if __name__ == "__main__":
    sys.exit(main())
