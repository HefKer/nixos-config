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

# Mute linter warnings
# ruff: noqa: F821
# pyright: reportUndefinedVariable=false
