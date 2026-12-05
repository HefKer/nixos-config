"""Prints kanata's layer each time it changes, held layers included, for the keymap viewer to follow.

One thread per kanata instance's TCP port, reconnecting while kanata restarts. The greeting each
connection opens with is skipped: on a host with two instances, the one whose keyboard is idle
would pull the viewer to its layer.
"""

import json
import socket
import sys
import threading
import time

lock = threading.Lock()


def follow(port):
    while True:
        try:
            with socket.create_connection(("127.0.0.1", port)) as sock:
                lines = sock.makefile(encoding="utf-8")
                next(lines, None)
                for line in lines:
                    try:
                        layer = json.loads(line)["LayerChange"]["new"]
                    except (ValueError, KeyError, TypeError):
                        continue
                    with lock:
                        print(layer, flush=True)
        except OSError:
            pass
        time.sleep(1)


for port in sys.argv[1:]:
    threading.Thread(target=follow, args=(int(port),), daemon=True).start()
threading.Event().wait()
