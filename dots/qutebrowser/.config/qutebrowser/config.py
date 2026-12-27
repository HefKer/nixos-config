config.load_autoconfig()  # Load settings done via the GUI

config.source("appearance.py")
config.source("privacy.py")
config.source("filepicker.py")
config.source("unbinds.py")
config.source("binds.py")
config.source("search_engines.py")
config.source("spotify.py")
config.source("printing.py")
config.source("injectfix.py")
config.source("devtoolssave.py")
config.source("tabreuse.py")
# Last, so every bind above is in the dump.
config.source("bindsdump.py")

# Reopen the last tabs on start. A clean quit, a system shutdown included, deletes
# the crash-recovery _autosave session, so without this the tabs are gone.
c.auto_save.session = True
# Always "default": unset, a quit overwrites whichever named session was loaded last.
c.session.default_name = "default"

# Lets greasemonkey/osugacha-gc.js call gc(). QtWebEngine 6.140's Blink never
# collects osugacha's garbage on its own (dots-issues#19). Needs a restart.
# force-prefers-reduced-motion: every site sees prefers-reduced-motion: reduce.
# osugacha's fights then skip skill casts and cut-ins and step at 0.45x the
# delay, and its card grids drop their looping CSS effects.
c.qt.args = ["js-flags=--expose-gc", "force-prefers-reduced-motion"]

c.completion.shrink = True
c.completion.quick = True
c.completion.use_best_match = True

c.input.insert_mode.auto_load = True
c.input.insert_mode.auto_enter = True
c.input.insert_mode.auto_leave = True
c.hints.auto_follow = "unique-match"
c.session.lazy_restore = True
c.confirm_quit = ["downloads"]
c.spellcheck.languages = ["en-US"]
c.downloads.location.directory = "~/Downloads"
c.downloads.location.suggestion = "both"
c.content.print_element_backgrounds = False
c.hints.scatter = False
c.content.autoplay = False
c.editor.command = [
    "wezterm",
    "start",
    "--always-new-process",
    "--class",
    "qute-editor",
    "--",
    "nvim",
    "+call cursor({line}, {column})",
    "{file}",
]

# Change start and default page
# Default: https://start.duckduckgo.com/
c.url.start_pages = ["https://github.com/hefker"]
c.url.default_page = "https://github.com/hefker"

# Mute linter warnings
# ruff: noqa: F821
# pyright: reportUndefinedVariable=false
