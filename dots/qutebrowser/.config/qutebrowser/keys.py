"""Batched stand-ins for config.bind / config.unbind.

config.bind applies each bind at once, and every key parser (one per mode, per
window) re-reads all binds on each change. Plain :config-source changes nothing,
so that's free; after --clear (`cc`) every bind is a real change: ~100 binds x
~13 parsers took 5.7 s of frozen browser. These only edit c.bindings.commands,
which qutebrowser applies once when the sourced file ends: 0.6 s.

Imported, so an edit here needs a restart; `cc` doesn't reload it.
"""

from qutebrowser.keyinput import keyutils
from qutebrowser.utils import message


def binder(c):
    """bind(key, command, mode="normal") and unbind(key, mode="normal") for c."""
    commands = c.bindings.commands

    def _set(key, command, mode):
        try:
            seq = str(keyutils.KeySequence.parse(key))
        except keyutils.KeyParseError as e:
            # config.bind reports a bad key and goes on; so does this.
            message.error(f"binding '{key}': {e}")
            return
        commands.setdefault(mode, {})[seq] = command

    def bind(key, command, mode="normal"):
        _set(key, command, mode)

    def unbind(key, mode="normal"):
        """Shadow a default bind; a custom one is removed by deleting its bind() line."""
        _set(key, None, mode)

    return bind, unbind
