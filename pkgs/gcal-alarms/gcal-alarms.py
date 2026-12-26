"""Keep an alarm LEAD before each timed event of a calendar's iCal feed whose alarm falls today.

An alarm's ID hashes the event UID and the occurrence's start, so every host
running this writes the same file with the same bytes.
"""

import hashlib
import json
import subprocess
import sys
import time
import urllib.request
from datetime import datetime, timedelta

import icalendar
import recurring_ical_events

ALARM = "@alarm@"
URL_FILE = "@urlFile@"
SOURCE = "gcal"
LEAD = 10 * 60


def log(*parts):
    print("gcal-alarms:", *parts, file=sys.stderr, flush=True)


def today_bounds(now):
    day = datetime.fromtimestamp(now).date()
    nxt = day + timedelta(days=1)
    # Naive midnights made aware in local time, so a DST day is 23 or 25 hours long.
    start = datetime(day.year, day.month, day.day).astimezone()
    end = datetime(nxt.year, nxt.month, nxt.day).astimezone()
    return start, end


def occurrences(cal, now):
    """{id: (alarm epoch, title)} for timed occurrences whose alarm falls today, past ones included."""
    start, end = today_bounds(now)
    start, end = start + timedelta(seconds=LEAD), end + timedelta(seconds=LEAD)
    want = {}
    for ev in recurring_ical_events.of(cal).between(start, end):
        if str(ev.get("STATUS", "")).upper() == "CANCELLED":
            continue
        dt = ev["DTSTART"].dt
        if not isinstance(dt, datetime):
            continue
        if dt.tzinfo is None:
            dt = dt.astimezone()
        # between() also returns events that began earlier and run into the window.
        if not start <= dt < end:
            continue
        at = int(dt.timestamp())
        uid = str(ev.get("UID", ""))
        aid = hashlib.sha256(f"{uid}\n{at}".encode()).hexdigest()[:8]
        title = " ".join(str(ev.get("SUMMARY", "")).split()) or "event"
        want[aid] = (at - LEAD, title)
    return want


def alarm(*args):
    return subprocess.run([ALARM, *args], capture_output=True, text=True)


def main():
    try:
        with open(URL_FILE) as f:
            url = f.read().strip()
        with urllib.request.urlopen(url, timeout=60) as r:
            cal = icalendar.Calendar.from_ical(r.read())
        # After the fetch, which may take a while, so no alarm added below is already past.
        now = int(time.time())
        want = occurrences(cal, now)
        listed = alarm("ls", "--json")
        if listed.returncode != 0:
            raise RuntimeError(listed.stderr.strip())
        have = {a["id"]: a for a in json.loads(listed.stdout)}
    except Exception as e:
        log(f"nothing changed: {e}")
        return 1

    failed = False

    def run(*args):
        nonlocal failed
        r = alarm(*args)
        if r.returncode != 0:
            failed = True
            log(r.stderr.strip())

    for aid, (at, title) in sorted(want.items()):
        cur = have.get(aid)
        if at <= now:
            continue
        if cur is None:
            # New, or cancelled by the user, which ls leaves out and add leaves cancelled.
            run("add", "--id", aid, "--source", SOURCE, f"@{at}", title)
        elif cur["source"] == SOURCE and cur["label"] != title and cur["at"] > now:
            # A renamed event; the alarm keeps its at=, which a snooze may have moved.
            run("add", "--id", aid, "--source", SOURCE, f"@{cur['at']}", title)
    for aid, cur in sorted(have.items()):
        if cur["source"] == SOURCE and aid not in want and cur["at"] > now:
            run("rm", "--source", SOURCE, aid)
    return 1 if failed else 0


sys.exit(main())
