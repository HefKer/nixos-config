"""go-palette: the Go palette's destinations (GLOSSARY.md › Go palette), for the shell launcher's goPalette plugin.

    go-palette list           every destination, one JSON object per line: kind, name, detail, id
    go-palette search QUERY   the search row for a query of `<engine> <text>`; nothing, and exit 1, for any other
    go-palette go ID          go to a destination: focused if it is already open, opened if not
"""

import json
import subprocess
import sys

from . import go, sources


def notify(text):
    subprocess.run(["notify-send", "-a", "Go palette", "Go palette", text], capture_output=True, check=False)


def main(argv):
    if len(argv) == 1 and argv[0] == "list":
        for row in sources.load():
            print(json.dumps(row))
        return 0
    if len(argv) == 2 and argv[0] == "search":
        try:
            engines = sources.searchengines(sources.config_home() / "qutebrowser")
        except (OSError, SyntaxError, ValueError):
            return 1
        found = sources.resolve(argv[1], engines)
        if not found:
            return 1
        engine, text = found
        print(json.dumps({"kind": "search", "name": f"Search {engine}: {text}", "detail": sources.search_url(engines[engine], text), "id": f"search:{engine} {text}"}))
        return 0
    if len(argv) == 2 and argv[0] == "go":
        try:
            go.go(argv[1])
        except (go.Fail, OSError, ValueError, KeyError) as err:
            notify(str(err))
            print(f"go-palette: {err}", file=sys.stderr)
            return 1
        subprocess.run(["repeat", "record", "go-palette", "go", argv[1]], capture_output=True, check=False)
        return 0
    print(__doc__, file=sys.stderr)
    return 2


sys.exit(main(sys.argv[1:]))
