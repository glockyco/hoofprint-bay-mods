#!/usr/bin/env python3
"""Sums up ride logs: ride_report.py FILE_OR_FOLDER...

For each ride: how it ended, the jumps, the mistakes and the key presses. Over all rides: how fast
the player answered each kind of hint and how many hints passed without the key.
"""

import csv
import re
import statistics
import sys
from collections import defaultdict
from pathlib import Path

EVENT = re.compile(r"# (\d+\.\d+) (\w+) ?(.*)")
KEY_FOR = {"Faster": "Faster", "Slower": "Slower", "BackUp": "Slower", "Select": "Select", "Praise": "Praise"}


def fields(text):
    return dict(part.split("=", 1) for part in text.split() if "=" in part)


def load(path):
    ride, summary, events, table = {}, {}, [], []
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("# ride "):
            ride = fields(line)
        elif line.startswith("# summary "):
            summary = fields(line)
        elif match := EVENT.match(line):
            events.append((float(match[1]), match[2], match[3]))
        elif not line.startswith("#"):
            table.append(line)
    return ride, summary, events, list(csv.DictReader(table))


def hints(events):
    """Each hint except the jump, which the jump's own timing judges.

    Yields its kind and the seconds from the moment the key was due to the key press, or None when
    the key never came. A negative time means that the player used the countdown to press early.
    """
    keys = [(time, detail) for time, kind, detail in events if kind == "key" and "ignored" not in detail]
    last = events[-1][0] if events else 0
    shown = [(time, *detail.split(" ", 1)) for time, kind, detail in events if kind == "hint"]
    slots = defaultdict(list)
    for time, slot, text in shown:
        slots[slot].append((time, text.split()))
    for entries in slots.values():
        index = 0
        while index < len(entries):
            start, words = entries[index]
            due = None if "soon" in words else start
            index += 1
            # The same hint goes from "soon" to "now" when its key is due.
            while index < len(entries) and entries[index][1][0] == words[0]:
                if due is None and "now" in entries[index][1]:
                    due = entries[index][0]
                index += 1
            end = entries[index][0] if index < len(entries) else last
            if words[0] not in KEY_FOR:
                continue
            # The key press itself hides the hint, so both can carry the same time.
            press = next((time for time, key in keys if key == KEY_FOR[words[0]] and start <= time <= end + 0.05), None)
            yield words[0], None if press is None else press - (due if due is not None else end)


def main(arguments):
    paths = [Path(argument) for argument in arguments]
    files = sorted(file for path in paths for file in (path.glob("*.csv") if path.is_dir() else [path]))
    if not files:
        sys.exit(__doc__)

    answers = defaultdict(list)
    offsets = defaultdict(list)
    for file in files:
        ride, summary, events, rows = load(file)
        if not ride:
            print(f"{file.name}: not a ride log of this version")
            continue
        count = lambda kind: sum(name == kind for _, name, _ in events)
        ending = next((detail for _, kind, detail in events if kind == "end"), "cut off, the game closed or crashed")
        jumps = [detail for _, kind, detail in events if kind == "jump"]
        timing = {name: sum(jump.startswith(name) for jump in jumps) for name in ("early", "good", "late")}
        for jump in jumps:
            data = fields(jump)
            offsets[data["gait"]].append(float(data["offset"]))
        for kind, seconds in hints(events):
            answers[kind].append(seconds)
        # One key can do two things, such as Space for jump and select, and then counts once.
        presses = len({time for time, kind, _ in events if kind == "key"})
        frames = [int(row["slowest_frame_ms"]) for row in rows]

        print(f"\n{file.name}")
        print(f"  mod {ride['mod']}, game {ride['game']}, help {ride['help']}, auto jump {ride['auto_jump']}")
        print(f"  horse: strength {ride['strength']}, endurance {ride['endurance']}, confidence {ride['trust']}, chance {float(ride['finish_chance']):.0%}, problem {ride['problem']}")
        print(f"  ended: {ending}")
        if summary:
            print(f"  time {summary['actual_time']} s, predicted {summary['first_prediction']} s, limit {ride['limit']} s, strength left {summary['strength_left']}, strength model off by {summary['worst_strength_error']}")
        print(f"  jumps: {timing['early']} early, {timing['good']} good, {timing['late']} late")
        print(f"  mistakes: {count('knock')} knocks, {count('fall')} falls, {count('refusal')} refusals, {summary.get('missed_gates', '?')} missed gates")
        for _, kind, detail in events:
            if kind == "mistake":
                number, reason = detail.split(" ", 1)
                print(f"    jump {number}: {reason}")
        print(f"  keys: {presses}, help changes: {count('help')}, slowest frame {max(frames, default=0)} ms, {sum(frame > 100 for frame in frames)} stutters over 100 ms")

    print("\nHints over all rides")
    for kind, times in sorted(answers.items()):
        answered = [time for time in times if time is not None]
        speed = f"median {statistics.median(answered):+.2f} s from the due moment" if answered else "never answered"
        print(f"  {kind:8} {len(times):4} shown, {len(times) - len(answered):4} not followed, {speed}")
    print("Jump key, seconds from the take-off point (negative is early)")
    for gait, values in sorted(offsets.items()):
        print(f"  {gait:8} {len(values):4} jumps, median {statistics.median(values):+.2f}, from {min(values):+.2f} to {max(values):+.2f}")


if __name__ == "__main__":
    main(sys.argv[1:])
