# Default binds taken away, each group with its reason. Sourced before binds.py,
# so a bind there can reuse a key freed here.
from keys import binder

bind, unbind = binder(c)

# The per-site toggles: [c]ookies, [s]cripts, [i]mages, [p]lugins x [h]ost,
# [H] host and subdomains, [u]rl x lowercase temporary / uppercase saved: 24 keys
# nobody can tell apart in the hint popup. binds.py keeps one per setting (tc, ts,
# ti); plugins (Flash-era) go entirely.
for setting in "cspi":
    for scope in "hHu":
        unbind(f"t{setting}{scope}")
        unbind(f"t{setting.upper()}{scope}")
# back/forward into a new tab; leaves t to the per-site toggles alone.
unbind("th")
unbind("tl")

# Duplicates of binds kept: co is x, ga is <Ctrl-T>, <F5>/<Ctrl-F5> are r/R,
# g0/g^ are <Alt-1>, g$ is <Alt-9>, <Ctrl-^> is <Ctrl-Tab>.
for key in ("co", "ga", "<F5>", "<Ctrl-F5>", "g0", "g^", "g$", "<Ctrl-^>"):
    unbind(key)
# Bound to nop.
unbind("<Ctrl-Shift-Tab>")
# Background-tab opens, unreachable anyway: binds.py's x (close other tabs) fires first.
unbind("xo")
unbind("xO")

# Primary selection (middle-click paste) copies and opens, unused on Wayland.
for key in ("yY", "yT", "yD", "yP", "yM", "pP", "PP", "wP"):
    unbind(key)

# Bookmarks: quickmarks cover saving pages.
for key in ("M", "gb", "gB"):
    unbind(key)

# Unused: increment/decrement the URL's last number; save config, :set, :set -t,
# :bind prompts (the : command line does these); S* lists (<Ctrl-h> is history).
for key in ("<Ctrl-A>", "<Ctrl-X>", "sf", "ss", "sl", "sk", "Ss", "Sb", "Sq", "Sh"):
    unbind(key)

# Passthrough mode sends every key to the page; entered by accident more than on purpose.
unbind("<Ctrl-V>")

# Mute linter warnings
# ruff: noqa: F821
# pyright: reportUndefinedVariable=false
