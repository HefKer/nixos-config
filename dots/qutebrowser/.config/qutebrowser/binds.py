import shlex

from keys import binder

# keys.py: bind() batches, so `cc` doesn't freeze the browser; config.bind would not.
bind, unbind = binder(c)

# --- General binds ---
if c.tabs.position == "top":
    bind("J", "tab-prev")
    bind("K", "tab-next")
else:
    bind("J", "tab-next")
    bind("K", "tab-prev")

bind("j", "scroll down")
bind("k", "scroll up")

bind("x", "tab-close -o")
bind("<Ctrl-d>", "scroll-page 0 0.5")
bind("<Ctrl-u>", "scroll-page 0 -0.5")
# scroll-page doesn't work sometimes, fake-key is better
bind("d", "fake-key <PgDown>")
bind("u", "fake-key <PgUp>")
bind("U", "undo")
bind("gD", "tab-clone")
bind("gp", "open -p {url}")  # reopen the current page in a private window
bind("gP", "cmd-set-text -s :open -p")  # prompt, then open in a private window
bind(";r", "hint all right-click")
# Recover removed/dead content: [w]ayback's latest snapshot of this page or a hinted
# link; reverse-search a hinted image with Google [l]ens
bind("gw", "open -t https://web.archive.org/web/{url}")
bind(";w", "hint links run open -t https://web.archive.org/web/{hint-url}")
bind(";l", "hint images userscript reverse-img")
# --- testing ---
# Hint outermost/overlay elements to escape stubborn dialogs
c.hints.selectors["outer"] = [
    "body",
    "html",
    "div[class*=overlay]",
    "div[class*=modal]",
    "div[class*=backdrop]",
]
bind(";o", "hint outer")
# --- \testing ---
# osugacha: [o]sug [t]ile [c]ard/[m]od/[i]tem/[s]tone/[d]etail: save the page's
# HTML as it is now + a screenshot to osugacha/hars/ (userscript symlinked from that repo)
for _k, _kind in {"c": "card", "m": "mod", "i": "item", "s": "stone", "d": "detail"}.items():
    bind(f",ot{_k}", f"spawn --userscript osug-tile {_kind}")
# Hint a paragraph and drop the caret at its start (Tridactyl-style caret placement)
# Source: https://github.com/vlify/qutebrowser-hint-caret
c.hints.selectors["para"] = [
    "p",
    "li",
    "h1",
    "h2",
    "h3",
    "h4",
    "h5",
    "h6",
    "blockquote",
    "dd",
    "dt",
    "pre",
    "td",
    "th",
    "figcaption",
]
bind("v", "hint para userscript caret-anchor")
# caret.js's inline <style> is refused under a strict CSP (GitHub); caret-anchor adopts the
# same rules as a constructed stylesheet, so the refusal is noise.
c.content.javascript.log_message.excludes["userscript:_qute_js"] = [
    "*Refused to apply inline style because it violates the following Content Security Policy directive: *"
]
bind("<Ctrl-h>", "history")
bind("cs", "config-source")
bind("cc", "config-source --clear")  # --clear so deleted binds drop
bind("cm", "quickmarks-reload")
# m's quickmark-save, with the name prompt opened holding the group Jev picks for the page
bind(",m", "spawn --userscript quickmark-file")
bind("cg", "greasemonkey-reload")
# refresh the adblock lists and regenerate the uBO scriptlets qutebrowser's adblock skips;
# the userscript runs :adblock-update itself, after mirroring the lists qutebrowser can't fetch
bind("cu", "spawn --userscript ubo-scriptlets")
bind("cn", "clear-messages")
bind("Q", "macro-record")
bind("q", "fake-key <Escape>")
bind("<Alt-Esc>", "fake-key <Escape>")

# --- Focus ---
JS = config.configdir / "js"
# Drop focus back to the page, e.g. off YouTube's volume slider
bind(";q", f"jseval -q -f {JS / 'blur.js'}")
# Hint a scrollable element or iframe to focus, so j/k etc. scroll it; with only
# two on screen, switch straight to the other one
bind(";s", "spawn --userscript js-hint --follow-lone scrollable")
c.hints.selectors["scrollable"] = ["[data-qb-hint=scrollable]"]
# Hint a file input, hidden ones too (drag-and-drop sites), to open the picker
bind(";u", "spawn --userscript js-hint upload normal")
c.hints.selectors["upload"] = ["[data-qb-hint=upload]"]
# osugacha: hint the route's recurring buttons (to the lift, auto, …) by text, with a real
# hint click; a lone one is clicked straight away. Lists per route in js/hint-osug.js
bind(";g", "spawn --userscript js-hint --follow-lone osug normal")
c.hints.selectors["osug"] = ["[data-qb-hint=osug]"]

# Yank the URL trimmed of tracking and site junk (userscripts/yank-link): yy as a URL,
# ym as a Markdown link whose title's brackets are escaped, ys without YouTube's
# start time (youtube-timestamp.js keeps t= current, so yy resumes there).
bind("yy", "spawn --userscript yank-link url {url:yank}")
bind("ym", "spawn --userscript yank-link markdown {url:yank}")
bind("ys", "spawn --userscript yank-link url --no-time {url:yank}")

bind("gG", "tab-give")

bind("T", "cmd-set-text -s :tab-select")

bind(
    ",,",
    "config-cycle statusbar.show always in-mode ;; config-cycle tabs.show always switching",
)  # cycle showing statusbar and tabs
bind(
    ",ut",
    "config-cycle tabs.show always switching",
)  # cycle showing tabs only

# [r]eader view of this article in the same tab, in the theme's colors; back returns
_READER_COLORS = " ".join(
    shlex.quote(str(color))
    for color in (
        c.colors.webpage.bg,
        c.colors.completion.fg,
        c.colors.completion.odd.bg,
        c.colors.statusbar.url.success.https.fg,
    )
)
c.aliases["reader"] = f"spawn --userscript reader {_READER_COLORS}"
bind(",ur", "reader")
# The view is a local file, which loads remote images only with this; its CSP blocks scripts
config.set("content.local_content_can_access_remote_urls", True, "file:///*/qute-reader/*")

# Trans[l]ate the page, or the selection, by sending it to the service: google or deepl
# (selections only); `:translate --service deepl` uses the other one once
TRANSLATE_SERVICE = "google"
TRANSLATE_TARGET = "en"
c.aliases["translate"] = (
    f"spawn --userscript translate --service {TRANSLATE_SERVICE} --target {TRANSLATE_TARGET}"
)
bind(",ul", "translate")

# Clear this site's storage, for a stuck login or bad site state
c.aliases["clear-site"] = f"jseval -f {JS / 'clear-site.js'}"

# --- Darkmode ---
bind(
    ",ud", "config-cycle colors.webpage.darkmode.enabled true false ;; reload"
)  # Toggle dark mode and reload the page automatically

# --- Spawn configs in nvim ---
bind("ce", "config-edit")


# Toggle dark mode for the current site (whole host, not just this page) and reload.
# false comes first: a host with no override reads as unset, and config-cycle
# then picks the first value, so true-first made the first press a no-op.
bind(
    ",uw",
    "config-cycle -u *://{url:host}/* colors.webpage.darkmode.enabled false true ;; reload",
)

# [t]oggle this site's [v]PN: its host on or off the proxy's direct list, so it
# connects from the home network instead of through Proton.
bind("tv", "spawn --userscript proxy-direct")

# [t]oggle per site, saved, this host and its subdomains: [c]ookies all <->
# no-3rdparty, [s]cripts, [i]mages. Replace the 24 defaults unbinds.py removes.
bind("tc", "config-cycle -p -u *://*.{url:host}/* content.cookies.accept all no-3rdparty ;; reload")
bind("ts", "config-cycle -p -u *://*.{url:host}/* content.javascript.enabled ;; reload")
bind("ti", "config-cycle -p -u *://*.{url:host}/* content.images ;; reload")


# --- Sessions ---
# Open cmd with quotes pre-filled, cursor moved inside via rl-backward-char
bind(",qL", 'cmd-set-text :session-load "" ;; rl-backward-char')
bind(
    ",ql", 'cmd-set-text :session-load --delete "" ;; rl-backward-char'
)  # --delete deletes saved session once loaded
bind(
    ",qs", 'cmd-set-text :session-save --only-active-window "" ;; rl-backward-char'
)
# Move a tab into a saved session without loading it (fuzzel picks the session):
# append it, then close it
bind(",qa", "spawn --userscript session-append --close")
bind(",qA", "hint links userscript session-append")  # a hinted link instead
# Open a tab from a saved session in a new tab (fuzzel picks session, then tab);
# like ,ql/,qL, lowercase removes it from the session and uppercase keeps it
bind(",qt", "spawn --userscript session-take")
bind(",qT", "spawn --userscript session-take --keep")

# --- [E]xternal Spawn Commands ---
# [b]rowsers
bind("ebz", "spawn zen-beta {url}")
bind("ebnz", "spawn zen-beta --blank-window {url}")
bind("ebh", "spawn helium {url}")
bind("ebnh", "spawn helium --new-window {url}")
# [f]ollow a hinted link into a new browser window
bind("ebfz", "hint links spawn zen-beta --blank-window {hint-url}")
bind("ebfh", "hint links spawn helium --new-window {hint-url}")
# [a]pp window (chromeless, no tabs/toolbar)
bind("ebah", "spawn helium --app={url}")
bind("ebfah", "hint links spawn helium --app={hint-url}")
# [p]hone (opened on mobile thru KDE Connect)
bind(
    "epp", "spawn kdeconnect-cli -d accffc5cb450442587102664350cbe3f --share {url}"
)
bind(
    "epf",
    "hint links spawn kdeconnect-cli -d accffc5cb450442587102664350cbe3f --share {hint-url}",
)

# Video binds ([m]pv)
bind(
    "emf",
    "hint links spawn --detach mpv {hint-url}",
)
bind(
    "emm", "spawn --detach mpv {url}"
)
# [d]ownload with ytdl, in the background
bind("emdf", "hint links spawn ytdl --background {hint-url}")
bind("emdF", "hint --rapid links spawn ytdl --background {hint-url}")
bind("emdd", "spawn ytdl --background {url}")
# Save a hinted image as a [M]eme; the way in for Reddit, which refuses meme-add's logged-out download of a post page
bind("eM", "hint images spawn --detach meme-add {hint-url}")
# [d]ownloads — act on the most recent download of this session
bind("edo", "download-open")
bind("edz", "download-open zathura {}")
# [f]ile the newest download into the directory Jev picks from download-dirs, confirmed in a menu
bind("edf", "spawn --userscript download-file")

# [y]outube [w]atch later — [a]dd, hinted [f], [c]lean downloaded, [r]emove hinted
bind("eywc", "spawn --userscript wl-clean")
bind("eywr", "spawn --userscript wl-hint-remove")
c.hints.selectors["yt-video"] = ['a[href*="/watch?v="]', 'a[href*="/shorts/"]']
bind("eywa", "spawn --userscript wl-add")
bind("eywf", "hint yt-video userscript wl-add")

# [r]eddit — save a post (current page or hinted post link)
c.hints.selectors["reddit-post"] = ['a[href*="/comments/"]']
bind("ers", "spawn --userscript reddit-save")
bind("erf", "hint reddit-post userscript reddit-save")


# Speed and volume of the page's video; speed mirrors YouTube's own >/< keys
# Binds can't hold newlines, so the file goes in as one line, minus its comments
VIDEO_JS = " ".join(
    line.strip()
    for line in (JS / "video.js").read_text().splitlines()
    if not line.lstrip().startswith("//")
)


def video(action, step):
    return f"jseval -w main ({VIDEO_JS})('{action}', {step})"


bind("<Alt-.>", video("speed", 0.25))
bind("<Alt-,>", video("speed", -0.25))
bind("<Alt-/>", video("speed", 0))
bind("<Alt-k>", video("volume", 0.05))
bind("<Alt-j>", video("volume", -0.05))

# --- Insert mode ---
# vim's Ctrl-A/Ctrl-X on the number at the caret; Alt+Up/Down so the text field
# keeps Ctrl+A (select all) and Ctrl+X (cut)
NUMBER_JS = " ".join(
    line.strip()
    for line in (JS / "number.js").read_text().splitlines()
    if not line.lstrip().startswith("//")
)
bind("<Alt-Up>", f"jseval -q ({NUMBER_JS})(1)", mode="insert")
bind("<Alt-Down>", f"jseval -q ({NUMBER_JS})(-1)", mode="insert")
# Paste as plain text, dropping the clipboard's formatting
bind("<Ctrl-Shift-v>", "insert-text -- {clipboard}", mode="insert")

## qutewarden ([p]asswords)
# Rare actions are aliases, so `:` completion finds them instead of a bind
c.aliases["vault-sync"] = "spawn --userscript qutewarden sync"
c.aliases["vault-status"] = "spawn --userscript qutewarden status"
bind(",pf", "spawn --userscript qutewarden fill")
bind(",pt", "spawn --userscript qutewarden totp")
bind(",pg", "spawn --userscript qutewarden generate")
bind(",pv", "spawn --userscript qutewarden vault --vault-allow-copy")
bind(",pc", "spawn --userscript qutewarden card")
bind(",pi", "spawn --userscript qutewarden identity")
bind(",pu", "spawn --userscript qutewarden unlock")
bind(",pl", "spawn --userscript qutewarden lock")

# Mute linter warnings
# ruff: noqa: F821
# pyright: reportUndefinedVariable=false
