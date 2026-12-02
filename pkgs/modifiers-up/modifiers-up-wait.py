"""Wait until no keyboard holds Ctrl, Alt, Shift or Super, then print "up".

Prints "held" instead if one is still down after the timeout, and "blind"
if no keyboard can be read. Reads only each keyboard's current key bitmap
(EVIOCGKEY), never its event stream, and reports nothing beyond those words.
"""

import fcntl
import glob
import os
import sys
import time

KEY_BYTES = 0x2FF // 8 + 1  # KEY_MAX
EV_KEY = 1
# A keyboard has letters and Enter; mice, power buttons and the like don't.
KEYBOARD_KEYS = (30, 44, 28)  # KEY_A, KEY_Z, KEY_ENTER
MODIFIERS = (29, 97, 56, 100, 42, 54, 125, 126)  # L/R Ctrl, Alt, Shift, Meta
POLL_S = 0.01
TIMEOUT_S = 30


def ioc_read(nr, size):
    return (2 << 30) | (size << 16) | (ord("E") << 8) | nr


EVIOCGBIT_KEY = ioc_read(0x20 + EV_KEY, KEY_BYTES)
EVIOCGKEY = ioc_read(0x18, KEY_BYTES)


def has(bits, code):
    return bits[code // 8] >> (code % 8) & 1


def keyboards():
    fds = []
    for path in glob.glob("/dev/input/event*"):
        try:
            fd = os.open(path, os.O_RDONLY | os.O_NONBLOCK)
        except OSError:
            continue
        try:
            bits = bytearray(KEY_BYTES)
            fcntl.ioctl(fd, EVIOCGBIT_KEY, bits)
        except OSError:
            os.close(fd)
            continue
        if all(has(bits, k) for k in KEYBOARD_KEYS):
            fds.append(fd)
        else:
            os.close(fd)
    return fds


def held(fds):
    for fd in fds:
        state = bytearray(KEY_BYTES)
        try:
            fcntl.ioctl(fd, EVIOCGKEY, state)
        except OSError:
            continue  # unplugged mid-wait
        if any(has(state, k) for k in MODIFIERS):
            return True
    return False


def main():
    fds = keyboards()
    if not fds:
        print("blind")
        return
    deadline = time.monotonic() + TIMEOUT_S
    while held(fds):
        if time.monotonic() > deadline:
            print("held")
            return
        time.sleep(POLL_S)
    print("up")
    sys.stdout.flush()


main()
