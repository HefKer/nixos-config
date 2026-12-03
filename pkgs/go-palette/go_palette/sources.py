"""Reading destinations from their sources: pure parsing, no side effects beyond reading files."""

import ast
import os
import re
import sys
import tomllib
from pathlib import Path
from urllib.parse import quote, urlsplit

def row(kind, name, detail, ident):
    return {"kind": kind, "name": name, "detail": detail, "id": f"{kind}:{ident}"}


def config_home():
    return Path(os.environ.get("XDG_CONFIG_HOME") or Path.home() / ".config")


def hand_kept_path(config):
    return config / "go-palette" / "destinations.toml"


def quickmarks_path(config):
    return config / "qutebrowser" / "quickmarks"


def warn(source, err):
    print(f"go-palette: {source}: {err}", file=sys.stderr)


def hand_kept(text):
    """The hand-kept file's one-offs and project agents, as TOML text."""
    data = tomllib.loads(text)
    oneoffs = [o for o in data.get("oneoff", []) if o.get("name") and o.get("command")]
    agents = [a for a in data.get("agent", []) if a.get("name") and a.get("dir")]
    for a in agents:
        a.setdefault("session", "default")
    return oneoffs, agents


def quickmarks(text):
    """name -> url; a name may hold spaces, the url is the line's last word."""
    marks = {}
    for line in text.splitlines():
        parts = line.strip().rsplit(None, 1)
        if len(parts) == 2:
            marks[parts[0]] = parts[1]
    return marks


def _is_searchengines(node):
    return (
        isinstance(node, ast.Attribute)
        and node.attr == "searchengines"
        and isinstance(node.value, ast.Attribute)
        and node.value.attr == "url"
    )


def searchengines(config_dir):
    """url.searchengines as config.py and the files it config.source()s set it, read without running them."""
    engines = {}

    def read(path, depth=0):
        tree = ast.parse(path.read_text(), str(path))
        # Statement by statement, so a later assignment wins as it would when qutebrowser runs the file.
        for node in (n for stmt in tree.body for n in ast.walk(stmt)):
            if isinstance(node, ast.Assign):
                for target in node.targets:
                    if _is_searchengines(target) and isinstance(node.value, ast.Dict):
                        engines.clear()
                        engines.update(ast.literal_eval(node.value))
                    elif isinstance(target, ast.Subscript) and _is_searchengines(target.value):
                        engines[ast.literal_eval(target.slice)] = ast.literal_eval(node.value)
            elif (
                isinstance(node, ast.Call)
                and isinstance(node.func, ast.Attribute)
                and node.func.attr == "source"
                and node.args
                and depth < 4
            ):
                sourced = path.parent / ast.literal_eval(node.args[0])
                if sourced.is_file():
                    read(sourced, depth + 1)

    read(config_dir / "config.py")
    engines.pop("DEFAULT", None)
    return engines


def resolve(query, engines):
    """(engine, text) for a query of `<engine> <text>`; None for anything else, which never becomes a web search."""
    parts = query.strip().split(None, 1)
    if len(parts) == 2 and parts[0] in engines:
        return parts[0], parts[1]
    return None


def search_url(template, text):
    """The engine's URL for text, filled in the way qutebrowser fills its placeholders."""
    fills = {"{unquoted}": text, "{semiquoted}": quote(text, safe="/"), "{quoted}": quote(text, safe=""), "{}": quote(text, safe="")}
    return re.sub(r"\{(?:unquoted|semiquoted|quoted|)\}", lambda m: fills[m.group(0)], template)


def base_url(template):
    parts = urlsplit(template)
    return f"{parts.scheme}://{parts.netloc}/"


def load(config=None):
    """Every destination as rows, one-offs, project agents, quickmarks, engines; a source that can't be read drops out."""
    config = config or config_home()
    rows = []
    try:
        oneoffs, agents = hand_kept(hand_kept_path(config).read_text())
    except (OSError, tomllib.TOMLDecodeError) as err:
        warn("destinations.toml", err)
        oneoffs, agents = [], []
    rows += [row("oneoff", o["name"], o["command"], o["name"]) for o in oneoffs]
    rows += [row("agent", a["name"], f"{a['dir']} · {a['session']}", a["name"]) for a in agents]
    try:
        marks = quickmarks(quickmarks_path(config).read_text())
    except OSError as err:
        warn("quickmarks", err)
        marks = {}
    rows += [row("quickmark", name, url, name) for name, url in marks.items()]
    try:
        engines = searchengines(config / "qutebrowser")
    except (OSError, SyntaxError, ValueError) as err:
        warn("searchengines", err)
        engines = {}
    rows += [row("engine", key, base_url(url), key) for key, url in engines.items()]
    return rows
