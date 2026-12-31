# qutebrowser

My [qutebrowser](https://qutebrowser.org/) config: Everforest, vertical icon-only
tabs, dark mode that leaves already-dark sites alone, and a pile of userscripts
and greasemonkey scripts for the things qutebrowser doesn't do on its own.

![Overview: icon-only tabs on the left, Everforest statusbar](screenshots/overview.png)

| Hints | Completion |
|---|---|
| ![Hint labels over a GitHub page](screenshots/hints.png) | ![The :set completion menu](screenshots/completion.png) |

## Layout

[`config.py`](.config/qutebrowser/config.py) sets general behaviour and
`config.source`s one module per topic:

| File | What it holds |
|---|---|
| [`appearance.py`](.config/qutebrowser/appearance.py) | Theme, left-hand icon-only tabs, dark mode, fonts |
| [`privacy.py`](.config/qutebrowser/privacy.py) | WebRTC, cookies, adblock lists |
| [`unbinds.py`](.config/qutebrowser/unbinds.py) | Default keybindings taken away, with the reason |
| [`binds.py`](.config/qutebrowser/binds.py) | Every keybinding, grouped by prefix |
| [`keys.py`](.config/qutebrowser/keys.py) | Batched `bind()`/`unbind()` the two above use instead of `config.bind` |
| [`search_engines.py`](.config/qutebrowser/search_engines.py) | Search engine shortcuts (`:open nix foo`, `:open aw foo`, …) |
| [`filepicker.py`](.config/qutebrowser/filepicker.py) | yazi as the file picker |
| [`printing.py`](.config/qutebrowser/printing.py) | Print-to-PDF fixes |
| [`spotify.py`](.config/qutebrowser/spotify.py) | Hand Spotify links to the desktop app |
| [`injectfix.py`](.config/qutebrowser/injectfix.py) | Workaround for page scripts dying after cross-site navigation |
| [`devtoolssave.py`](.config/qutebrowser/devtoolssave.py) | Lets DevTools save files (Export HAR, Save as) through the download prompt |
| [`tabreuse.py`](.config/qutebrowser/tabreuse.py) | Links to an already open site, and quickmarks to an open route, reuse its tab |
| [`js/`](.config/qutebrowser/js/) | Small scripts the binds run through `jseval` |
| [`greasemonkey/`](.config/qutebrowser/greasemonkey/) | Per-site userscripts |
| [`userscripts/`](.local/share/qutebrowser/userscripts/) | qutebrowser userscripts, linked to `~/.local/share/qutebrowser/userscripts` |

## Worth stealing

Each entry is self-contained enough to copy on its own. Its links point to the
file as it is now and to the commit that added it, which explains why.

### Browsing

- <a id="private-window"></a>**Private window from a prompt.** `gP` prompts for
  a URL or search and opens it in a private window. `gp` reopens the current page
  in one. Private browsing is per-window in qutebrowser, so there are no private
  tabs. [`binds.py`](.config/qutebrowser/binds.py) ·
  [470fcdb](https://github.com/HefKer/dots/commit/470fcdb)
- <a id="dark-mode"></a>**Dark mode that doesn't wreck dark sites.** It asks
  sites for their native dark theme, skips backgrounds that are already dark, and
  inverts logos but not photos. `,uw` toggles dark mode for the whole host and
  works on the first press. [`appearance.py`](.config/qutebrowser/appearance.py) ·
  [5180c1e](https://github.com/HefKer/dots/commit/5180c1e)
- <a id="office-cell-cursor"></a>**No yellow-square cursor in Excel Online.**
  QtWebEngine draws CSS `cursor: cell` from a Chromium bitmap that comes out as
  a solid yellow square, ignoring the cursor theme. On Office and SharePoint
  pages `cell` becomes `crosshair`, whether the page sets it inline, in its
  HTML or from a stylesheet; resize cursors are left alone.
  [`office-cell-cursor.js`](.config/qutebrowser/greasemonkey/office-cell-cursor.js)
- <a id="yank-link"></a>**Clean links when yanking.** `yy` and hint yanks drop
  some 30 tracking parameters (`fbclid`, `gclid`, `si`, …); YouTube links keep
  only the video, playlist and start time, and Amazon ones shrink to `/dp/<id>`.
  `ys` also drops YouTube's `t=`, and `ym`'s Markdown link escapes brackets in
  the title and parentheses in the URL.
  [`yank-link`](.local/share/qutebrowser/userscripts/yank-link) ·
  [`privacy.py`](.config/qutebrowser/privacy.py)
- <a id="slidev-mirror"></a>**Screen Mirror without the extra prompt.** Pages on
  `localhost:3030`, Slidev's dev server, can ask for screen capture without
  qutebrowser's own prompt; the desktop portal's picker still asks what to share.
  Every other address still prompts.
  [`privacy.py`](.config/qutebrowser/privacy.py)
- <a id="escape-dialogs"></a>**Escape stubborn dialogs.** `;o` hints overlays,
  modals and backdrops, so you can click out of a popup that ignores Escape.
  [`binds.py`](.config/qutebrowser/binds.py)
- <a id="caret-hints"></a>**Hint a paragraph into caret mode.** `v` hints
  paragraphs, list items and headings and drops the caret at the start of the
  chosen one, Tridactyl-style.
  [`caret-anchor`](.local/share/qutebrowser/userscripts/caret-anchor) ·
  [f5cbd7a](https://github.com/HefKer/dots/commit/f5cbd7a)
- <a id="scrollable-hints"></a>**Focus a scrollable area by hint.** `;s` hints
  scrollable elements and iframes so `j`/`k` scroll the one you pick. With
  exactly two on screen it jumps straight to the other one. `;q` drops focus back
  to the page, for example off YouTube's volume slider.
  [`js-hint`](.local/share/qutebrowser/userscripts/js-hint),
  [`js/hint-scrollable.js`](.config/qutebrowser/js/hint-scrollable.js) ·
  [c22ec3b](https://github.com/HefKer/dots/commit/c22ec3b),
  [ae16efa](https://github.com/HefKer/dots/commit/ae16efa)
- <a id="upload-hints"></a>**Hint hidden file inputs.** `;u` hints every file
  input, including the hidden ones behind drag-and-drop zones, and opens the
  picker with a real click. [`js/hint-upload.js`](.config/qutebrowser/js/hint-upload.js) ·
  [9fe8f48](https://github.com/HefKer/dots/commit/9fe8f48)
- <a id="download-file"></a>**Downloads filed by a decision model.** `edf`
  takes the newest download and asks
  [Jev](https://docs.typesafe.ai/llms.txt) which directory it belongs in, going
  by its name, the page it came from and what each directory already holds. A
  menu lists the directories likeliest first, so Enter accepts the guess and
  any other row overrides it. The directories are listed in a gitignored
  `download-dirs` file, one a line, so they stay off the repo.
  [`download-file`](.local/share/qutebrowser/userscripts/download-file),
  [`scripts/jev`](../scripts/jev)
- <a id="quickmark-file"></a>**Quickmarks filed into their group.** Quickmark
  names start with a group word (`csa calendar`, `gh stars`). `,m` asks
  [Jev](https://docs.typesafe.ai/llms.txt), a decision model, which existing
  group the page fits, and opens the name prompt with that group typed. A page
  that fits none gets an empty prompt.
  [`quickmark-file`](.local/share/qutebrowser/userscripts/quickmark-file),
  [`scripts/jev`](../scripts/jev)
- <a id="file-picker"></a>**yazi as the file picker.** Upload dialogs open yazi
  in a terminal instead of Qt's picker.
  [`filepicker.py`](.config/qutebrowser/filepicker.py)
- <a id="number-step"></a>**vim's Ctrl-A/Ctrl-X in text fields.** In insert
  mode, `Alt+Up`/`Alt+Down` step the number the caret touches, or the next one
  on its line. Zero padding is kept, the edit goes on the field's undo stack, and
  the page gets a real `input` event. Ctrl+A and Ctrl+X stay select-all and cut.
  `Ctrl+Shift+V` pastes the clipboard as plain text.
  [`js/number.js`](.config/qutebrowser/js/number.js),
  [`binds.py`](.config/qutebrowser/binds.py)
- <a id="reader"></a>**Reader view in the theme's colors.** `,ur` (or
  `:reader`) turns the current article into a clean page of title and body,
  coloured from the theme and in the browser's own fonts, in the same tab so
  back returns to it. A page with no article says so and stays as it was. Built
  on Mozilla's Readability, like qutebrowser's bundled `readability-js`; the
  output is sanitized and its CSP blocks scripts.
  [`reader`](.local/share/qutebrowser/userscripts/reader),
  [`binds.py`](.config/qutebrowser/binds.py)
- <a id="translate"></a>**Translate a page or a selection, no API key.** `,ul`
  (or `:translate`) opens the page through Google Translate's `translate.goog`
  proxy in the same tab, so back returns to the original; with text selected,
  only that text goes to the service's text page, in a new tab. The service
  (Google or DeepL, which has no keyless whole-page form) and the target
  language are one setting each. Refuses local and private names and
  addresses (localhost, `home.arpa`, the tailnet), which the service couldn't
  fetch anyway.
  [`translate`](.local/share/qutebrowser/userscripts/translate),
  [`binds.py`](.config/qutebrowser/binds.py)
- <a id="clear-site"></a>**Clear one site's storage.** `:clear-site` asks
  first, then clears the current site's localStorage, sessionStorage,
  IndexedDB, Cache Storage, service workers and the cookies script can reach,
  and reloads: the fix for a stuck login or bad site state without clearing
  every site. Other origins and HttpOnly cookies are left alone, and the message
  says so. Runs through `:jseval`, so a strict CSP doesn't stop it; a part that
  throws is reported and the rest still cleared.
  [`js/clear-site.js`](.config/qutebrowser/js/clear-site.js),
  [`binds.py`](.config/qutebrowser/binds.py)
- <a id="web-app-instance"></a>**One site as its own app.** A second
  qutebrowser with a persistent basedir of its own opens claude.ai in a window
  apart from the main browser, keeps its own sign-in, and carries its own
  Wayland app-id for a summon key and window rules. It links the main config's
  files, so binds and theme match, hides the tab bar, and keeps the GUI-written
  `autoconfig.yml` and quickmarks to itself.
  [`scripts/claude-duet`](../scripts/claude-duet)
- <a id="web-app-voice"></a>**A global key for a web app's voice button.** One
  niri bind starts Claude Duet's voice conversation, and again ends it, from
  any window, with the Duet window hidden or not, and focus stays put. The
  bind sends a userscript to the instance over IPC; the instance runs with
  `new_instance_open_target tab-silent`, so the command neither raises the
  window nor takes focus. The userscript finds the control in the live DOM by
  its aria-label, the end control first, and clicks it with `:click-element`,
  a real mouse event the page treats as a user gesture. No control, or no
  instance, notifies on the desktop.
  [`duet-voice`](.local/share/qutebrowser/userscripts/duet-voice),
  [`scripts/claude-duet-voice`](../scripts/claude-duet-voice)

### Sessions

- <a id="session-append"></a>**Park a tab in a saved session without loading
  it.** `,qa` picks a session with fuzzel, appends the current tab and closes it.
  `,qA` does the same for a hinted link.
  [`session-append`](.local/share/qutebrowser/userscripts/session-append) ·
  [1c89fbc](https://github.com/HefKer/dots/commit/1c89fbc),
  [a410f06](https://github.com/HefKer/dots/commit/a410f06)
- <a id="session-take"></a>**Pull one tab back out of a session.** `,qt` picks a
  session and then one of its tabs with fuzzel and opens it, removing it from the
  session. `,qT` keeps it there.
  [`session-take`](.local/share/qutebrowser/userscripts/session-take) ·
  [8cd8721](https://github.com/HefKer/dots/commit/8cd8721)

### Video and YouTube

- <a id="mpv"></a>**Send video to mpv.** `emm` plays the current page in mpv and
  `emf` a hinted link, with subtitles. [`binds.py`](.config/qutebrowser/binds.py)
- <a id="ytdl"></a>**Download in the background, then watch.** `emdd` downloads
  the current page and `emdf` / `emdF` hinted links with yt-dlp in a transient
  systemd user unit: a toast names each title as it starts, the finished file
  opens in mpv with its subtitles embedded, and a failure gives a critical toast
  naming the unit whose journal holds the log. No terminal window.
  [`ytdl`](../scripts/ytdl)
- <a id="video-keys"></a>**Speed and volume keys for any HTML5 video.**
  `Alt-.` / `Alt-,` change the speed and `Alt-j` / `Alt-k` the volume.
  [`js/video.js`](.config/qutebrowser/js/video.js) ·
  [c22ec3b](https://github.com/HefKer/dots/commit/c22ec3b)
- <a id="youtube-adblock"></a>**YouTube ad blocking.** qutebrowser's built-in
  adblock skips uBlock Origin's scriptlet rules, which is what YouTube needs.
  [`youtube-prune.js`](.config/qutebrowser/greasemonkey/youtube-prune.js) ports
  uBO's youtube.com filters, and
  [`youtube-ab.js`](.config/qutebrowser/greasemonkey/youtube-ab.js) skips anything
  that gets through. Expect to keep this one in sync as YouTube changes.
  [a7c3a33](https://github.com/HefKer/dots/commit/a7c3a33),
  [3dca3f8](https://github.com/HefKer/dots/commit/3dca3f8)
- <a id="youtube-timestamp"></a>**Resume where you left off.**
  [`youtube-timestamp.js`](.config/qutebrowser/greasemonkey/youtube-timestamp.js)
  keeps `t=<n>s` in the URL as the video plays, so a saved session or a yanked
  URL resumes at that point. [e169b73](https://github.com/HefKer/dots/commit/e169b73)
- <a id="youtube-misc"></a>**Smaller YouTube fixes.** Hide Shorts
  ([`youtube-no-shorts.js`](.config/qutebrowser/greasemonkey/youtube-no-shorts.js)),
  hide Playables
  ([`youtube-no-playables.js`](.config/qutebrowser/greasemonkey/youtube-no-playables.js)),
  force 1080p ([`youtube-quality.js`](.config/qutebrowser/greasemonkey/youtube-quality.js))
  and skip sponsor segments
  ([`sponsorblock-lite.js`](.config/qutebrowser/greasemonkey/sponsorblock-lite.js)).
- <a id="instagram"></a>**Instagram without ads, comments kept open on reels.**
  [`instagram-no-ads.js`](.config/qutebrowser/greasemonkey/instagram-no-ads.js)
  takes the ads out of the feed, reels and stories data before the page renders
  it, so no empty slide is left to scroll past.
  [`instagram-reel-comments.js`](.config/qutebrowser/greasemonkey/instagram-reel-comments.js)
  opens the comments again on each reel, since Instagram closes them on every
  scroll, and gives the focus back so `j` / `k` still move between reels.
- <a id="twitch-ffz"></a>**FrankerFaceZ on Twitch, with auto-claim on.**
  [`twitch-ffz.js`](.config/qutebrowser/greasemonkey/twitch-ffz.js) loads FFZ
  without its injector's settings provider, which needs GM APIs qutebrowser
  lacks. It then turns on FFZ's auto-claim for channel points and drops, which
  are off by default and saved per browser profile, so a fresh profile gets them
  too.

### Fixes for qutebrowser gaps

- <a id="ubo-scriptlets"></a>**Popunder and new-tab blocking.**
  [`ubo-scriptlets`](.local/share/qutebrowser/userscripts/ubo-scriptlets) generates
  a greasemonkey script from the adblock lists' `nowoif` and `set-cookie` rules,
  which qutebrowser's adblock ignores. `cu` refreshes the lists and regenerates it.
  [8ad2499](https://github.com/HefKer/dots/commit/8ad2499)
- <a id="paywalls"></a>**Paywall bypass without the extension.** The
  [Bypass Paywalls Clean](https://gitflic.ru/project/magnolia1234/bypass-paywalls-clean-filters)
  filter list blocks paywall scripts through the adblock, and
  [`ubo-scriptlets`](.local/share/qutebrowser/userscripts/ubo-scriptlets) ports
  the parts the adblock skips: element hiding and the scriptlets that unlock
  articles by stripping paywall classes, clearing meter cookies and stubbing the
  page's paywall flags. gitflic refuses qutebrowser's download, so `cu` mirrors
  the list with curl and points the adblock at the copy
  ([`privacy.py`](.config/qutebrowser/privacy.py)).
- <a id="injectfix"></a>**Hints and userscripts dying after a cross-site
  navigation.** QtWebEngine skips a page's scripts after some cross-site
  navigations, which leaves hints and greasemonkey dead in that tab.
  [`injectfix.py`](.config/qutebrowser/injectfix.py) routes them into the
  profile's script collection instead.
  [a2be125](https://github.com/HefKer/dots/commit/a2be125)
  ([qutebrowser#8925](https://github.com/qutebrowser/qutebrowser/issues/8925))
- <a id="devtools-save"></a>**DevTools file saving.** QtWebEngine compiles
  DevTools' saving out, so Export HAR and Save as do nothing.
  [`devtoolssave.py`](.config/qutebrowser/devtoolssave.py) adds
  [`js/devtools-save.js`](.config/qutebrowser/js/devtools-save.js) to every
  profile, which turns those saves into downloads, so they land on the normal
  download prompt.
- <a id="printing"></a>**Printing to a named PDF.** On Wayland, Qt's print dialog
  offers no filename and saves a low-resolution image of the page.
  [`printing.py`](.config/qutebrowser/printing.py) prints to a PDF through a
  normal filename prompt, catches `print()` calls from inside frames, and leaves
  page backgrounds out so dark mode doesn't print dark pages.
  [220f237](https://github.com/HefKer/dots/commit/220f237),
  [54f484d](https://github.com/HefKer/dots/commit/54f484d)
- <a id="tabreuse"></a>**Links reuse an open site's tab.** A link that would open
  a new foreground tab (`target=_blank`, tab hints) or a URL arriving from
  outside (`xdg-open`, e.g. a notification's action) switches to a tab already
  on that site instead, navigating it when the path differs. Only sites in
  `REUSE` are affected; middle-click and other background opens always get a
  new tab, and a link never reuses the tab it was clicked in. On any site, a
  quickmark (`b`, `B`, `wb`) whose route (site and path, query ignored) is
  already open focuses that tab instead of loading it again. The tab remembers
  which quickmark opened it, so the quickmark still finds it after redirects, and
  quickmarks sharing a route (one site's several accounts) keep separate tabs.
  [`tabreuse.py`](.config/qutebrowser/tabreuse.py)
- <a id="proxy-direct"></a>**Per-site VPN from the browser.** qutebrowser has
  one proxy for everything, so it points at a local Privoxy that sends traffic
  out through the VPN except for the domains on a direct list. `tv` adds or
  removes the current page's host from that list, and the next request already
  uses the change.
  [`proxy-direct`](.local/share/qutebrowser/userscripts/proxy-direct) ·
  [`privoxy.nix`](../../homes/modules/privoxy.nix)
- <a id="spotify"></a>**Spotify links open the app.** Track, album, playlist and
  similar links go to the Spotify desktop app instead of the web player.
  [`spotify.py`](.config/qutebrowser/spotify.py) ·
  [5bd8683](https://github.com/HefKer/dots/commit/5bd8683)
- <a id="batched-binds"></a>**`config-source --clear` in under a second.**
  `config.bind` applies each bind at once, and every key parser re-reads all
  binds on each one; after a clear, ~100 binds froze the browser for 5.7 s. A
  helper writes them into `c.bindings.commands` instead, applied once per file:
  0.6 s, same binds.
  [`keys.py`](.config/qutebrowser/keys.py)
- <a id="qutefifo"></a>**Userscript messages a page can't inject into.**
  qutebrowser splits a `QUTE_FIFO` line on `;;` and line breaks before it looks
  at quotes, so a page title with `;; spawn …` in it, echoed in a userscript's
  message, runs that spawn. The userscripts write through one module that keeps
  free text a single argument while it reads the same, and percent-encodes what
  would split a URL.
  [`qutefifo.py`](.local/share/qutebrowser/userscripts/qutefifo.py)

## Using it yourself

- **Theme.** `appearance.py` imports `everforest` from `themes/`, which is a
  symlink to a separate repo that isn't public yet. Swap that import for your own
  colours, or for a published qutebrowser theme.
- **Hardcoded bits.** A few binds name things only my machine has: the KDE
  Connect device id behind `epp`/`epf`, `~/.local/bin/ytdl`, and the `zen-beta`
  and `helium` browsers in the `eb…` binds. Change or drop them.
- **Try it safely.** `qutebrowser --basedir <empty dir>` with these files copied
  into `<dir>/config/` runs the config without touching your profile.
  [`scripts/qute-sandbox`](../scripts/qute-sandbox) does the same from the shell.

### Dependencies

- **Videos:** [mpv](https://mpv.io/), [yt-dlp](https://github.com/yt-dlp/yt-dlp),
  mpv-sponsorblock
- **Pickers:** [fuzzel](https://codeberg.org/dnkl/fuzzel) for the session
  userscripts, and [yazi](https://yazi-rs.github.io/) +
  [WezTerm](https://wezterm.org/) for the file picker
- **Adblock:** the [adblock](https://pypi.org/project/adblock/) Python package, and curl for the mirrored paywall list.
  Run `:adblock-update` once.
- **Passwords:** the `,q…` binds call
  [qutewarden](https://github.com/HefKer/qutewarden), a Bitwarden userscript kept
  in its own repo.
- **Reader view:** Node.js with `@mozilla/readability`, `jsdom` and
  `dompurify`, found through `NODE_PATH`; the script's interpreter is
  `qute-reader-node`, a wrapper that sets it (the nixos flake builds it from
  readability-cli's bundle).
- **Spellcheck (en-US)**, on NixOS:

  ```sh
  "$(find "$(nix-store --query --outputs "$(which qutebrowser)")" -iname 'dictcli.py' | head -1)" install en-US
  ```
