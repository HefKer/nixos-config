"""Unit tests for muted-talk's call detection, meter target and talk timing."""

import importlib.util
import sys
import unittest

spec = importlib.util.spec_from_file_location("muted_talk", sys.argv.pop(1))
mt = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mt)

MIC = "alsa_input.usb-MOTU_M2.HiFi__Mic1__source"


def node(oid, mute=None, **props):
    info = {"props": {k.replace("_", "."): v for k, v in props.items()}}
    if mute is not None:
        info["params"] = {"Props": [{"mute": mute, "softMute": False}]}
    return {"id": oid, "type": "PipeWire:Interface:Node", "info": info}


def link(oid, out, inp):
    return {"id": oid, "type": "PipeWire:Interface:Link", "info": {"output-node-id": out, "input-node-id": inp}}


def default_source(name):
    return {
        "id": 49,
        "type": "PipeWire:Interface:Metadata",
        "props": {"metadata.name": "default"},
        "metadata": [{"subject": 0, "key": "default.audio.source", "value": {"name": name}}],
    }


def graph(mute, *extra):
    g = mt.Graph()
    g.apply(
        [
            default_source(MIC),
            {"id": 76, "type": "PipeWire:Interface:Node", "info": {"props": {
                "node.name": "alsa_input.hw_M2_0", "media.class": "Audio/Source/Internal"}}},
            {"id": 73, "type": "PipeWire:Interface:Node", "info": {
                "props": {"node.name": MIC, "media.class": "Audio/Source",
                          "api.alsa.split.name": "alsa_input.hw_M2_0", "api.alsa.split.position": "[AUX0]",
                          "api.alsa.split.hw-position": "[AUX0,AUX1]"},
                "params": {"Props": [{"mute": mute, "softMute": False}]}}},
            {"id": 41, "type": "PipeWire:Interface:Node", "info": {"props": {
                "node.name": "soundboard-mic", "media.class": "Audio/Source"}}},
            # The soundboard chain's capture is passive, so it never counts as a call.
            {"id": 43, "type": "PipeWire:Interface:Node", "info": {"props": {
                "node.name": "soundboard-pass", "media.class": "Stream/Input/Audio", "node.passive": True}}},
            link(109, 73, 43),
            *extra,
        ]
    )
    return g


def stream(oid, app):
    return {"id": oid, "type": "PipeWire:Interface:Node", "info": {"props": {
        "node.name": app, "application.name": app, "media.class": "Stream/Input/Audio"}}}


DISCORD = [stream(200, "WEBRTC VoiceEngine"), link(201, 41, 200)]
HW = mt.Target("alsa_input.hw_M2_0", "AUX0,AUX1", 0)


class Target(unittest.TestCase):
    def test_muted_in_a_call_meters_the_split_parent_channel(self):
        self.assertEqual(graph(True, *DISCORD).meter_target(), HW)

    def test_muted_without_a_call_meters_nothing(self):
        self.assertIsNone(graph(True).meter_target())

    def test_unmuted_in_a_call_meters_nothing(self):
        self.assertIsNone(graph(False, *DISCORD).meter_target())

    def test_a_non_call_app_recording_is_no_call(self):
        self.assertIsNone(graph(True, stream(200, "OBS"), link(201, 73, 200)).meter_target())

    def test_browser_and_webex_meetings_count(self):
        for app in ["Chromium input", "Firefox", "WebexAudioCapture_-883116705", "teams-for-linux"]:
            self.assertEqual(graph(True, stream(200, app), link(201, 73, 200)).meter_target(), HW, app)

    def test_dictation_suppresses_it(self):
        g = graph(True, *DISCORD, stream(300, "voxtype"), link(301, 73, 300))
        self.assertIsNone(g.meter_target())

    def test_a_monitor_capture_is_no_call(self):
        sink = {"id": 84, "type": "PipeWire:Interface:Node", "info": {"props": {
            "node.name": "speakers", "media.class": "Audio/Sink"}}}
        self.assertIsNone(graph(True, sink, stream(200, "Firefox"), link(201, 84, 200)).meter_target())

    def test_mute_update_and_removal_are_followed(self):
        g = graph(False, *DISCORD)
        g.apply([{"id": 73, "type": "PipeWire:Interface:Node", "info": {
            "change-mask": ["params"], "params": {"Props": [{"mute": True, "softMute": False}]}}}])
        self.assertEqual(g.meter_target(), HW)
        g.apply([{"id": 201, "info": None}])
        self.assertIsNone(g.meter_target())

    def test_a_plain_source_is_metered_itself(self):
        g = mt.Graph()
        g.apply([default_source("laptop-mic"), node(1, mute=True, node_name="laptop-mic", media_class="Audio/Source"),
                 stream(2, "vesktop"), link(3, 1, 2)])
        self.assertEqual(g.meter_target(), mt.Target("laptop-mic"))


def feed(talk, pattern, start=0.0):
    """Feeds a string of blocks, '#' loud and '.' quiet; returns the block indexes that warned."""
    hits = []
    for i, c in enumerate(pattern):
        if talk.block(-20.0 if c == "#" else -70.0, start + i * mt.BLOCK_S):
            hits.append(i)
    return hits


class Timing(unittest.TestCase):
    def test_a_sentence_warns_once_after_the_hold(self):
        hits = feed(mt.Talk(), "#" * 60)
        self.assertEqual(hits, [int(mt.HOLD_S / mt.BLOCK_S) - 1])

    def test_speech_with_short_pauses_still_warns(self):
        self.assertEqual(len(feed(mt.Talk(), "####." * 10)), 1)

    def test_a_cough_does_not_warn(self):
        self.assertEqual(feed(mt.Talk(), "......######" + "." * 40), [])

    def test_typing_clicks_do_not_warn(self):
        for pattern in ["#..", "#."]:
            self.assertEqual(feed(mt.Talk(), pattern * 200), [], pattern)

    def test_a_new_stretch_within_the_cooldown_stays_quiet(self):
        t = mt.Talk()
        gap = "." * 60
        self.assertEqual(len(feed(t, "#" * 30 + gap + "#" * 30)), 1)

    def test_a_new_stretch_after_the_cooldown_warns_again(self):
        t = mt.Talk()
        feed(t, "#" * 30 + "." * 60)
        self.assertEqual(len(feed(t, "#" * 30, start=mt.COOLDOWN_S + 5)), 1)

    def test_one_long_stretch_warns_once(self):
        self.assertEqual(len(feed(mt.Talk(), "#" * int(3 * mt.COOLDOWN_S / mt.BLOCK_S))), 1)

    def test_levels(self):
        self.assertLess(mt.level_db([0] * 800), -150)
        self.assertAlmostEqual(mt.level_db([32767, -32767] * 400), 0.0, places=2)


class Channels(unittest.TestCase):
    def test_only_the_mic_channel_is_measured(self):
        meter = object.__new__(mt.Meter)
        meter.target, meter.pcm = mt.Target("hw", "AUX0,AUX1", 1), b""
        meter.block_bytes = int(mt.RATE * mt.BLOCK_S) * 2 * 2
        loud_second = mt.array.array("h", [0, 32767] * int(mt.RATE * mt.BLOCK_S)).tobytes()
        self.assertAlmostEqual(list(meter.levels(loud_second))[0], 0.0, places=2)
        meter.target = mt.Target("hw", "AUX0,AUX1", 0)
        self.assertLess(list(meter.levels(loud_second))[0], -150)


class Parse(unittest.TestCase):
    def test_dumps_split_on_the_top_level_bracket(self):
        p = mt.Dumps()
        text = b'[\n  {\n    "id": 1,\n    "a": [\n      1\n    ]\n  }\n]\n[\n  {\n    "id": 2\n  }\n]\n'
        self.assertEqual(list(p.feed(text[:20])), [])
        self.assertEqual([d[0]["id"] for d in p.feed(text[20:])], [1, 2])


if __name__ == "__main__":
    unittest.main(argv=[sys.argv[0]])
