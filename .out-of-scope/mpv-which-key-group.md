# wlr-which-key: a media group for mpv

The leader menu has no group of `playerctl` entries (play/pause, seek, next,
speed) for controlling mpv without focusing it.

## Why this is out of scope

The global media keys already reach mpv: its MPRIS plugin is installed, and the
media keys and the DMS media widget act on the active player. A leader group
would be a second, slower path (leader, group key, action) to the same
play/pause and next, and the entries it would add beyond those (seek, speed) are
things done while looking at the video, where mpv's own keys are one press.

The leader menu earns its entries by being the only keyboard path to something;
this one wouldn't be.

Reopen this if there's a concrete action wanted on an unfocused mpv that the
media keys can't do.

## Prior requests

- HefKer/nixos-issues#251: "wlr-which-key: a media group for mpv via playerctl"
