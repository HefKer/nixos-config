"""Warns when the user talks into the muted default mic while a call app records a mic.

Follows `pw-dump --monitor` for the default source's mute, the capture streams and their links.
While muted in a call it meters the mic ahead of the mute with a passive `pw-record`, and sustained
speech posts a DMS toast and flashes the bar's mic icon.
"""

import array
import json
import math
import os
import re
import selectors
import signal
import subprocess
import sys
import time

# Tunables: speech is BLOCK_S blocks louder than THRESHOLD_DB; talk time grows by each loud block,
# shrinks by DECAY times each quiet one, and HOLD_S of it is a stretch of talking.
THRESHOLD_DB = -42.0
HOLD_S = 1.0
DECAY = 0.5
BLOCK_S = 0.05
# No second warning this soon after one, even for a new stretch.
COOLDOWN_S = 20.0
RATE = 16000

CALL_APPS = re.compile(
    r"webrtc|voiceengine|vesktop|discord|webex|teams|slack|zoom|firefox|chrom|brave|helium|qutebrowser|qtwebengine",
    re.I,
)
DICTATION_APPS = re.compile(r"voxtype", re.I)
# "monitor" in the name keeps DMS's privacy indicator from counting the meter as a recording app.
METER_NAME = "muted-talk-monitor"
TOAST = "muted-talk"


class Graph:
    """What pw-dump has reported: nodes, links and the default source's name."""

    def __init__(self):
        self.nodes = {}
        self.links = {}
        self.default_source = None

    def apply(self, dump):
        for obj in dump:
            oid = obj.get("id")
            info = obj.get("info")
            kind = obj.get("type")
            if kind == "PipeWire:Interface:Metadata":
                self._metadata(obj)
                continue
            if info is None and "metadata" not in obj:
                self.nodes.pop(oid, None)
                self.links.pop(oid, None)
                continue
            if kind == "PipeWire:Interface:Node":
                # An update repeats only what changed, so it merges into what is known.
                node = self.nodes.setdefault(oid, {"props": {}, "mute": False})
                node["props"].update(info.get("props") or {})
                for props in (info.get("params") or {}).get("Props", []):
                    if "mute" in props or "softMute" in props:
                        node["mute"] = bool(props.get("mute")) or bool(props.get("softMute"))
            elif kind == "PipeWire:Interface:Link":
                self.links[oid] = (info.get("output-node-id"), info.get("input-node-id"))

    def _metadata(self, obj):
        if (obj.get("props") or {}).get("metadata.name") != "default":
            return
        for entry in obj.get("metadata") or []:
            if entry.get("subject") == 0 and entry.get("key") == "default.audio.source":
                value = entry.get("value")
                self.default_source = value.get("name") if isinstance(value, dict) else None

    def node_named(self, name):
        for node in self.nodes.values():
            if node["props"].get("node.name") == name:
                return node
        return None

    def recording_apps(self):
        """Labels of the non-passive streams recording a real source; monitors capture a sink, so they don't count."""
        apps = []
        for out_id, in_id in self.links.values():
            out, inp = self.nodes.get(out_id), self.nodes.get(in_id)
            if not out or not inp:
                continue
            props = inp["props"]
            if props.get("media.class") != "Stream/Input/Audio" or str(props.get("node.passive", False)).lower() != "false":
                continue
            if out["props"].get("media.class") != "Audio/Source":
                continue
            apps.append(
                " ".join(
                    str(props.get(k, ""))
                    for k in ("application.name", "application.process.binary", "node.name")
                )
            )
        return apps

    def meter_target(self):
        """(node name, channel position) of the default mic ahead of its mute, or None while it isn't muted in a call."""
        source = self.node_named(self.default_source) if self.default_source else None
        if not source or not source["mute"]:
            return None
        apps = self.recording_apps()
        if not any(CALL_APPS.search(a) for a in apps) or any(DICTATION_APPS.search(a) for a in apps):
            return None
        props = source["props"]
        # A UCM split source (the MOTU's Mic1) mutes in its own loopback, so its hardware parent still carries the voice.
        parent = props.get("api.alsa.split.name")
        if parent and parent != props.get("node.name"):
            position = str(props.get("api.alsa.split.position", "")).strip("[] ")
            return parent, position or None
        # Elsewhere the source is metered as it is; if its mute silences it, nothing fires.
        return props.get("node.name"), None


class Talk:
    """Turns block levels into at most one warning per stretch of talking."""

    def __init__(self):
        self.talk = 0.0
        self.warned = False
        self.last_warn = -math.inf

    def block(self, db, now):
        """Feeds one block's level; True when it should warn."""
        if db >= THRESHOLD_DB:
            self.talk += BLOCK_S
        else:
            self.talk = max(0.0, self.talk - DECAY * BLOCK_S)
        # Float steps never land on zero exactly; under half a block counts as the stretch over.
        if self.talk < BLOCK_S / 2:
            self.warned = False
        if self.talk >= HOLD_S and not self.warned:
            self.warned = True
            if now - self.last_warn >= COOLDOWN_S:
                self.last_warn = now
                return True
        return False

    def reset(self):
        self.talk = 0.0
        self.warned = False


def level_db(samples):
    if not samples:
        return -math.inf
    rms = math.sqrt(sum(s * s for s in samples) / len(samples))
    return 20 * math.log10(max(rms, 1e-9) / 32768)


def dms(*args):
    subprocess.run(["dms", "ipc", "call", *args], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)


def warn():
    dms("toast", "dismiss", TOAST)
    dms("toast", "warnWith", "You're muted", "", "", TOAST)
    dms("micStatus", "flash")


def start_meter(target):
    name, position = target
    props = f"{{ node.passive = true, node.name = {METER_NAME}, media.name = {METER_NAME}"
    if position:
        props += f", audio.position = [ {position} ]"
    props += " }"
    return subprocess.Popen(
        ["pw-record", "--raw", "--target", name, "--rate", str(RATE), "--channels", "1",
         "--format", "s16", "--latency", f"{int(BLOCK_S * 1000)}ms", "-P", props, "-"],
        stdout=subprocess.PIPE,
        stderr=subprocess.DEVNULL,
    )


def stop_meter(meter):
    if meter and meter.poll() is None:
        meter.terminate()
        meter.wait()


class Dumps:
    """Splits pw-dump --monitor output, JSON arrays whose closing bracket sits alone on a line."""

    def __init__(self):
        self.buf = b""

    def feed(self, chunk):
        self.buf += chunk
        while (end := self.buf.find(b"\n]\n")) != -1:
            text, self.buf = self.buf[: end + 3], self.buf[end + 3 :]
            yield json.loads(text)


def main():
    graph, talk, parser = Graph(), Talk(), Dumps()
    monitor = subprocess.Popen(["pw-dump", "--monitor", "--no-colors"], stdout=subprocess.PIPE)
    meter, target, pcm = None, None, b""
    block_bytes = int(RATE * BLOCK_S) * 2
    sel = selectors.DefaultSelector()
    sel.register(monitor.stdout, selectors.EVENT_READ, "dump")
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(0))

    def drop_meter():
        nonlocal meter, pcm
        if meter:
            sel.unregister(meter.stdout)
            stop_meter(meter)
        meter, pcm = None, b""

    try:
        while True:
            for key, _ in sel.select():
                chunk = os.read(key.fileobj.fileno(), 65536)
                if key.data == "dump":
                    if not chunk:
                        # pw-dump ends when PipeWire goes away; failing lets systemd restart against the new daemon.
                        return 1
                    for dump in parser.feed(chunk):
                        graph.apply(dump)
                    want = graph.meter_target()
                    if want == target:
                        continue
                    drop_meter()
                    if target and not want:
                        # Unmuting, or the call ending, ends the warning at once.
                        dms("toast", "dismiss", TOAST)
                    talk.reset()
                    target = want
                    if target:
                        meter = start_meter(target)
                        sel.register(meter.stdout, selectors.EVENT_READ, "pcm")
                elif not chunk:
                    # The meter died (its node went away); the next graph change starts a new one.
                    drop_meter()
                    target = None
                else:
                    pcm += chunk
                    while len(pcm) >= block_bytes:
                        samples = array.array("h", pcm[:block_bytes])
                        pcm = pcm[block_bytes:]
                        if talk.block(level_db(samples), time.monotonic()):
                            warn()
    finally:
        drop_meter()
        monitor.terminate()


if __name__ == "__main__":
    sys.exit(main())
