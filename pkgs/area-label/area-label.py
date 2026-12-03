"""Give open issues that have no area label one, from Jev's answers (HefKer/nixos-issues#268).

    area-label [--dry-run] [--repo OWNER/NAME]

Each issue is asked about once: a number Jev has answered for is kept in the state file, so an
issue no area fits isn't sent again every hour. Issues about security stay off TypeSafe and are
left for triage.
"""

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

GH = "@gh@"
REPO = "HefKer/nixos-issues"

# Shown to Jev as "Is `issue` about <definition>?"; the keys are the label names on GitHub.
AREAS = {
    "agents": "AI agents and their tooling: Claude Code, herdr, issue triage, the attention queue, or local AI models",
    "desktop-shell": "the desktop shell: niri, DankMaterialShell, the bar and its widgets, window rules, summon",
    "nix-infra": "the NixOS flake itself: host configs, disk layout, hardware detection, flake updates, builds, CI, syncing between hosts",
    "dots": "a tool configured in the dotfiles that no narrower area covers: the fish shell, the kanata keyboard remapper, git, wlr-which-key, small scripts",
    "nvim": "the nvim editor: its plugins, keymaps, modules and bugs",
    "qutebrowser": "the qutebrowser web browser: its settings, userscripts, binds and bugs",
    "phone": "the Android phone: adb, automations on the phone, its settings baseline, apps on it, and how it links to the computers",
    "homelab": "the home server or hub, the home network and router, self-hosted services",
    "hardware": "buying, selling or fixing physical devices and peripherals",
    "audio": "sound: microphone, earbuds, speakers, the soundboard, PipeWire, speech to text",
    "memes": "the meme tools: picking, browsing and making memes",
    "security": "privacy, sandboxing, encryption, secrets, or permissions",
    "study": "reading someone else's config or project for ideas",
    "automations": "triggers and modes on the computers: alarms, timers, switching modes by context (not on the phone)",
}
# `dots` is for what none of these covers.
NARROWER_THAN_DOTS = {"nvim", "qutebrowser", "desktop-shell"}

REPO_FACTS = (
    "The issues track a personal NixOS setup. Every program an issue names is installed and configured "
    "in that setup, so a bug or wish about a program is work on that program's area."
)
YES = 0.7
BODY_MAX = 6000

# TypeSafe keeps request text for an unpublished time, so these stay with whoever triages.
PRIVATE_TITLE = re.compile(
    r"privacy|security|sandbox|secure boot|encrypt|password|bitwarden|secrets?\b|\bsops\b|"
    r"threat|prompt injection|polkit|sudo|privoxy",
    re.I,
)


class Failure(Exception):
    pass


def gh(*args):
    done = subprocess.run([GH, *args], capture_output=True, text=True, check=False)
    if done.returncode:
        raise Failure(f"gh {' '.join(args[:2])} failed: {done.stderr.strip()}")
    return done.stdout


def jev_path():
    path = os.environ.get("AREA_LABEL_JEV") or shutil.which("jev") or str(Path.home() / ".local/bin/jev")
    if not Path(path).exists():
        raise Failure(f"jev not found at {path}")
    return path


def is_private(issue):
    return any(label["name"] == "security" for label in issue["labels"]) or bool(PRIVATE_TITLE.search(issue["title"]))


def request(issue):
    questions = {
        name: {
            "type": "noul",
            "instructions": f"Is `issue` about {text}?",
            "criteria": {
                "true": f"The work the issue asks for is on {text}",
                "false": "The issue only mentions it in passing, or is about something else",
            },
        }
        for name, text in AREAS.items()
    }
    state = {"repo": REPO_FACTS, "issue": {"title": issue["title"], "body": (issue["body"] or "")[:BODY_MAX]}}
    return {"state": state, "questions": questions}


def ask(issue):
    """Jev's probability for each area; a failed call raises, never reads as a no."""
    done = None
    for _ in range(3):  # jev gives up after 20 s; a long body can time out once
        done = subprocess.run(
            [sys.executable, jev_path(), "ask"],
            input=json.dumps(request(issue)), capture_output=True, text=True, check=False,
        )
        if not done.returncode:
            break
    if done.returncode:
        raise Failure(f"jev failed on #{issue['number']}: {done.stderr.strip()}")
    try:
        answers = json.loads(done.stdout)
        answers = answers.get("answers", answers)
        return {name: float(answers[name]["noul"]) for name in AREAS}
    except (ValueError, KeyError, TypeError) as error:
        raise Failure(f"unreadable answer for #{issue['number']}: {error}") from None


def pick(probabilities):
    chosen = {name for name, p in probabilities.items() if p >= YES}
    if chosen & NARROWER_THAN_DOTS:
        chosen.discard("dots")
    return sorted(chosen)


def main():
    parser = argparse.ArgumentParser(prog="area-label", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--dry-run", action="store_true", help="print what would be labelled; ask Jev but record and edit nothing")
    parser.add_argument("--repo", default=REPO)
    args = parser.parse_args()

    state_dir = Path(os.environ.get("XDG_STATE_HOME") or Path.home() / ".local/state") / "area-label"
    asked_file = state_dir / f"{args.repo.replace('/', '_')}.json"
    asked = set(json.loads(asked_file.read_text())) if asked_file.exists() else set()

    issues = json.loads(gh("issue", "list", "--repo", args.repo, "--state", "open", "--limit", "1000",
                           "--json", "number,title,body,labels"))
    todo = [i for i in issues
            if not any(label["name"] in AREAS for label in i["labels"]) and i["number"] not in asked]

    failures = 0
    for issue in sorted(todo, key=lambda i: i["number"]):
        n = issue["number"]
        if is_private(issue):
            print(f"#{n} kept off TypeSafe, left for triage: {issue['title']}")
            continue
        try:
            labels = pick(ask(issue))
            if labels and not args.dry_run:
                gh("issue", "edit", str(n), "--repo", args.repo, "--add-label", ",".join(labels))
        except Failure as error:
            print(error, file=sys.stderr)
            failures += 1
            continue
        print(f"#{n} {'+' + ','.join(labels) if labels else 'no area fits'}: {issue['title']}")
        if not args.dry_run:
            asked.add(n)
            state_dir.mkdir(parents=True, exist_ok=True)
            asked_file.write_text(json.dumps(sorted(asked)))
    return 1 if failures else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Failure as error:
        print(f"area-label: {error}", file=sys.stderr)
        sys.exit(2)
