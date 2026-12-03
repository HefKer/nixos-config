"""Sets each table game's Steam launch option to `game-env %command%` in every account's localconfig.vdf.

Usage: game-env-apply GAMES_JSON. Steam must be closed: it keeps the file in memory and rewrites it on exit.
"""

import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

import vdf

OPTION = "game-env %command%"
APPS_PATH = ("UserLocalConfigStore", "Software", "Valve", "Steam", "apps")


def dump(node, depth=0):
    # Steam's own layout: tab indent, two tabs between key and value, unescaped as read.
    pad = "\t" * depth
    out = []
    for key, value in node.items():
        if isinstance(value, dict):
            out.append(f'{pad}"{key}"\n{pad}{{\n{dump(value, depth + 1)}{pad}}}\n')
        else:
            out.append(f'{pad}"{key}"\t\t"{value}"\n')
    return "".join(out)


def child(node, key):
    # Case-insensitive, as Steam reads keys; the first match, so duplicates stay untouched.
    for k in node.keys():
        if k.lower() == key.lower():
            return k
    return None


def apply(path, games):
    raw = path.read_text(encoding="utf-8")
    data = vdf.loads(raw, mapper=vdf.VDFDict, escaped=False)
    if dump(data) != raw:
        print(f"{path}: layout isn't the one this writes back; left alone", file=sys.stderr)
        return False

    node = data
    for key in APPS_PATH:
        found = child(node, key)
        if found is None:
            node[key] = vdf.VDFDict()
            found = key
        node = node[found]

    changed = []
    for app_id, name in games.items():
        app_key = child(node, app_id)
        if app_key is None:
            node[app_id] = vdf.VDFDict()
            app_key = app_id
        app = node[app_key]
        opt_key = child(app, "LaunchOptions")
        old = app[opt_key] if opt_key else ""
        if old != OPTION:
            # VDFDict appends a duplicate on plain assignment; (0, key) replaces the first.
            app[(0, opt_key) if opt_key else "LaunchOptions"] = OPTION
            changed.append(f"{name} ({app_id}): {old!r} -> {OPTION!r}")

    if not changed:
        return True
    backup = path.with_name(f"{path.name}.{time.strftime('%Y%m%d-%H%M%S')}.bak")
    shutil.copy2(path, backup)
    tmp = path.with_name(path.name + ".game-env.tmp")
    tmp.write_text(dump(data), encoding="utf-8")
    os.replace(tmp, path)
    print(f"{path} (backup {backup.name}):")
    for line in changed:
        print(f"  {line}")
    return True


def main():
    games = json.loads(Path(sys.argv[1]).read_text())
    if subprocess.run(["pgrep", "-u", str(os.getuid()), "-x", "steam"], capture_output=True).returncode == 0:
        print("Steam is running; quit it, then run game-env-apply")
        return 0
    root = Path(os.environ.get("XDG_DATA_HOME", Path.home() / ".local/share")) / "Steam/userdata"
    configs = sorted(p for p in root.glob("*/config/localconfig.vdf") if p.parts[-3].isdigit())
    if not configs:
        print(f"No localconfig.vdf under {root}", file=sys.stderr)
        return 1
    ok = all([apply(p, games) for p in configs])
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
