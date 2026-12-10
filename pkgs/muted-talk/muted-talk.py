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
from typing import NamedTuple

# Tunables: speech is BLOCK_S blocks louder than THRESHOLD_DB; talk time grows by each loud block,
# shrinks by DECAY times each quiet one, and HOLD_S of it is a stretch of talking.
THRESHOLD_DB = -48.0
HOLD_S = 1.0
DECAY = 1.0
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


class Target(NamedTuple):
    """What the meter records: a node, its channel layout, and which channel is the mic."""

    node: str
    channel_map: str | None = None
    channel: int = 0

    @property
    def channels(self):
        return len(self.channel_map.split(",")) if self.channel_map else 1


def position_list(value):
    return [p.strip() for p in str(value or "").strip("[] ").split(",") if p.strip()]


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
        """The Target of the default mic ahead of its mute, or None while it isn't muted in a call."""
        source = self.node_named(self.default_source) if self.default_source else None
        if not source or not source["mute"]:
            return None
        apps = self.recording_apps()
        if not any(CALL_APPS.search(a) for a in apps) or any(DICTATION_APPS.search(a) for a in apps):
            return None
        props = source["props"]
        # A UCM split source (the MOTU's Mic1) mutes in its own loopback, so its hardware parent still carries the voice.
        parent = props.get("api.alsa.split.name")
        hw = position_list(props.get("api.alsa.split.hw-position"))
        own = position_list(props.get("api.alsa.split.position"))
        if parent and parent != props.get("node.name") and own and own[0] in hw:
            # A stream's audio.position prop alone downmixes every channel, so the parent's full layout is recorded.
            return Target(parent, ",".join(hw), hw.index(own[0]))
        # Elsewhere the source is metered as it is; if its mute silences it, nothing fires.
        return Target(props.get("node.name"))


class Talk:
    """Turns block levels into at most one warning per stretch of talking."""

    def __init__(self):
        self.held_s = 0.0
        self.warned = False
        self.last_warn = -math.inf

    def block(self, db, now):
        """Feeds one block's level; True when it should warn."""
        if db >= THRESHOLD_DB:
            self.held_s += BLOCK_S
        else:
            self.held_s = max(0.0, self.held_s - DECAY * BLOCK_S)
        # Float steps never land on zero exactly; under half a block counts as the stretch over.
        if self.held_s < BLOCK_S / 2:
            self.warned = False
        if self.held_s >= HOLD_S and not self.warned:
            self.warned = True
            if now - self.last_warn >= COOLDOWN_S:
                self.last_warn = now
                return True
        return False

    def reset(self):
        self.held_s = 0.0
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


class Meter:
    """A passive pw-record of the target, turned into one level per block of its mic channel."""

    def __init__(self, target):
        self.target = target
        args = ["pw-record", "--raw", "--target", target.node, "--rate", str(RATE), "--channels", str(target.channels)]
        if target.channel_map:
            args += ["--channel-map", target.channel_map]
        props = f"{{ node.passive = true, node.name = {METER_NAME}, media.name = {METER_NAME} }}"
        args += ["--format", "s16", "--latency", f"{int(BLOCK_S * 1000)}ms", "-P", props, "-"]
        self.proc = subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
        self.pcm = b""
        self.block_bytes = int(RATE * BLOCK_S) * 2 * target.channels

    def levels(self, chunk):
        self.pcm += chunk
        while len(self.pcm) >= self.block_bytes:
            frames = array.array("h", self.pcm[: self.block_bytes])
            self.pcm = self.pcm[self.block_bytes :]
            yield level_db(frames[self.target.channel :: self.target.channels])

    def close(self):
        if self.proc.poll() is None:
            self.proc.terminate()
            self.proc.wait()
        self.proc.stdout.close()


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
    meter, target, retry_at = None, None, 0.0
    sel = selectors.DefaultSelector()
    sel.register(monitor.stdout, selectors.EVENT_READ, "dump")
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(0))

    def drop_meter():
        nonlocal meter
        if meter:
            sel.unregister(meter.proc.stdout)
            meter.close()
        meter = None

    try:
        while True:
            for key, _ in sel.select():
                if key.data == "dump":
                    chunk = os.read(key.fd, 65536)
                    if not chunk:
                        # pw-dump ends when PipeWire goes away; failing lets systemd restart against the new daemon.
                        return 1
                    for dump in parser.feed(chunk):
                        graph.apply(dump)
                    wanted = graph.meter_target()
                    if wanted != target:
                        drop_meter()
                        if target and not wanted:
                            dms("toast", "dismiss", TOAST)
                        talk.reset()
                        target, retry_at = wanted, 0.0
                    # A meter that died is retried no faster than every few seconds, however often the graph changes.
                    if target and not meter and time.monotonic() >= retry_at:
                        meter = Meter(target)
                        sel.register(meter.proc.stdout, selectors.EVENT_READ, meter)
                # A batch can still hold the meter this dump just replaced.
                elif key.data is meter:
                    chunk = os.read(key.fd, 65536)
                    if not chunk:
                        drop_meter()
                        retry_at = time.monotonic() + 5
                        continue
                    for db in meter.levels(chunk):
                        if talk.block(db, time.monotonic()):
                            warn()
    finally:
        drop_meter()
        monitor.terminate()


if __name__ == "__main__":
    sys.exit(main())
