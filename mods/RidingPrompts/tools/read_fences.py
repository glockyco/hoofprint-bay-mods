#!/usr/bin/env python3
"""Read which jumps clear each fence, and when to press the key for them, and write src/Planning/Fences.tsv.

    uv run --no-project --python 3.12 --with UnityPy python tools/read_fences.py GAME_FOLDER

Two boxes, one for the front and one for the hind legs, decide in the game whether a fence falls. This
moves both boxes along each jump animation over the shape of each fence, on level ground and on slopes,
and tries every moment around the game's own take-off point. Run it again after a game update.
"""

import collections
import glob
import math
import multiprocessing
import os
import re
import struct
import sys
import zlib

import UnityPy

SLOPES = (0, -4, 4)
SPEED = {"WALK": 1.0, "TROT": 2.5, "CANTER": 4.25, "GALLOP": 6.5}
# Measured from recorded jumps: the front of the horse and its height above the ground, both from its
# own position, and the seconds by which the animation lags behind the key. Height and lag are the ones
# that best tell the clean jumps from the knocked ones in 597 jumps of a player.
HORSE_FRONT = 0.62
HORSE_HEIGHT = 0.89
# From a horse that backs up to the part of a fence behind it that stops it, also from recorded rides.
HORSE_REAR = 1.0
ANIMATION_LAG = 0.02
BOXES = {zlib.crc32(p.encode()): p for p in ("HLP_Horse", "HLP_Horse/ColliderLegsFront", "HLP_Horse/ColliderLegsBack")}
TRIGGERS = ("JumpoffWTC", "JumpoffGallop", "Refusal")
# The ground changes its height at a bank, which clears() does not know. These are the moments that came
# out clean when a test horse jumped the obstacles in the game at set moments, with a little room to spare.
MEASURED = {
    "CrossCountry BankUp 70": {"CANTER": "60x4:-12:12:fall", "GALLOP": "60x4:-6:10:fall"},
    "CrossCountry BankDown 70": {"CANTER": "60x4:-14:9:fall", "GALLOP": "60x4:-12:10:fall"},
    "CrossCountry BankUp 90": {"CANTER": "90x4:-16:12:fall", "GALLOP": "60x4:4:17:fall"},
    "CrossCountry BankUp Normandy": {"GALLOP": "90x4:-15:10:fall"},
}


def curves(clip):
    """A function (path, attribute, time) for the three values of a transform's position, scale or angle."""
    tree = clip.read_typetree()
    data = tree["m_MuscleClip"]["m_Clip"]
    data = data.get("data", data)
    words = data["m_StreamedClip"]["data"]
    raw = struct.pack(f"<{len(words)}I", *words)
    keys = collections.defaultdict(list)
    at = 0
    while at < len(raw):
        time, count = struct.unpack_from("<fi", raw, at)
        at += 8
        for _ in range(count):
            index, a, b, c, value = struct.unpack_from("<i4f", raw, at)
            at += 20
            keys[index].append((time, a, b, c, value))
    constant = data["m_ConstantClip"]["data"]
    first_constant = data["m_StreamedClip"]["curveCount"] + data["m_DenseClip"]["m_CurveCount"]
    start = {}
    index = 0
    for binding in tree["m_ClipBindingConstant"]["genericBindings"]:
        is_transform = binding["typeID"] == 4
        if is_transform and binding["path"] in BOXES:
            start[BOXES[binding["path"]], binding["attribute"]] = index
        index += {1: 3, 2: 4, 3: 3, 4: 3}.get(binding["attribute"], 1) if is_transform else 1

    def value(index, time):
        if index not in keys:
            place = index - first_constant
            return constant[place] if 0 <= place < len(constant) else 0.0
        key = keys[index][0]
        for candidate in keys[index]:
            if candidate[0] > time:
                break
            key = candidate
        since = time - key[0] if key[0] > -1e30 else 0.0
        return ((key[1] * since + key[2]) * since + key[3]) * since + key[4]

    def read(path, attribute, time, default):
        index = start.get((path, attribute))
        return default if index is None else tuple(value(index + i, time) for i in range(3))

    return read, tree["m_MuscleClip"]["m_StopTime"]


def rotate(x, y, degrees):
    cos, sin = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return x * cos - y * sin, x * sin + y * cos


def box(read, legs, time):
    """The corners of a box from the horse's own position."""
    position, scale, angle = 1, 3, 4
    horse = [read("HLP_Horse", a, time, d) for a, d in ((position, (0, 0, 0)), (scale, (1, 1, 1)), (angle, (0, 0, 0)))]
    path = "HLP_Horse/ColliderLegs" + legs
    own = [read(path, a, time, d) for a, d in ((position, (0, 0, 0)), (scale, (1, 1, 1)), (angle, (0, 0, 0)))]
    corners = []
    for u, v in ((-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)):
        x, y = rotate(u * own[1][0], v * own[1][1], own[2][2])
        x, y = rotate((x + own[0][0]) * horse[1][0], (y + own[0][1]) * horse[1][1], horse[2][2])
        corners.append((x + horse[0][0], y + horse[0][1]))
    return corners


def overlap(a, b):
    for shape in (a, b):
        for (x1, y1), (x2, y2) in zip(shape, shape[1:] + shape[:1]):
            nx, ny = y2 - y1, x1 - x2
            pa = [nx * x + ny * y for x, y in a]
            pb = [nx * x + ny * y for x, y in b]
            if max(pa) <= min(pb) or max(pb) <= min(pa):
                return False
    return True


def read_jumps(env):
    """Height and airtime to the end of the flight and the places of both boxes during the jump."""
    jumps = {}
    for obj in env.objects:
        if obj.type.name != "AnimationClip":
            continue
        match = re.match(r"AnimJumpAirtime(\d)Height(\d+)$", obj.peek_name() or "")
        if match:
            read, stop = curves(obj)
            times = [i / 100 for i in range(math.ceil(stop * 100))]
            # Here the game goes back to the speed of the pace, while the hind legs are still in the air.
            end = next(e["time"] for e in obj.read_typetree()["m_Events"] if e["functionName"] == "NextJumpPossible")
            jumps[int(match[2]), int(match[1])] = end, [(t, box(read, "Front", t), box(read, "Back", t)) for t in times]
    return jumps


def read_fences(env):
    """Name to (height, airtime, extra cost, shapes, take-off triggers, solid shapes) for each kind of fence."""
    managers = [o for o in env.objects if o.type.name == "TagManager"]
    tags = managers[0].read_typetree()["tags"]
    fences = {}
    for obj in env.objects:
        if obj.type.name != "GameObject" or not (obj.peek_name() or "").startswith("RidingObstacle "):
            continue
        fence = obj.read()
        name = plain(fence.m_Name)
        components = [c.component for c in fence.m_Component]
        script = next((c for c in components if c.type.name == "MonoBehaviour" and is_obstacle(c)), None)
        if name in fences or script is None:
            continue
        shapes, triggers, solid = [], {}, []

        def visit(transform, x, y, scale):
            part = transform.m_GameObject.read()
            tag = tags[part.m_Tag - 20000] if 20000 <= part.m_Tag < 20000 + len(tags) else ""
            for entry in part.m_Component:
                kind = entry.component.type.name
                if kind == "PolygonCollider2D" and tag in ("Knockable", "Solid"):
                    tree = entry.component.deref().read_typetree()
                    dx, dy = tree["m_Offset"]["x"], tree["m_Offset"]["y"]
                    for path in tree["m_Points"]["m_Paths"]:
                        shapes.append([(x + scale * (p["x"] + dx), y + scale * (p["y"] + dy)) for p in path])
                        if tag == "Solid":
                            solid.append(shapes[-1])
                elif kind == "BoxCollider2D" and tag in TRIGGERS:
                    tree = entry.component.deref().read_typetree()
                    triggers[tag] = x + scale * (tree["m_Offset"]["x"] - tree["m_Size"]["x"] / 2)
            for child in transform.m_Children:
                child = child.read()
                visit(child, x + scale * child.m_LocalPosition.x, y + scale * child.m_LocalPosition.y, scale * child.m_LocalScale.x)

        visit(next(c for c in components if c.type.name == "Transform").read(), 0, 0, 1)
        fences[name] = (*obstacle_fields(script), shapes, triggers, solid)
    return fences


def plain(name):
    return re.sub(r" \(\d+\)$", "", name.removeprefix("RidingObstacle ")).strip()


def is_obstacle(pointer):
    script = pointer.deref().read(check_read=False).m_Script
    return script.read().m_ClassName == "SidescrollerObstacle"


def obstacle_fields(pointer):
    """The ideal height and airtime of the jump, and its extra cost.

    The build has no field layout for its own scripts. The numbers follow two lists of varying length,
    so this looks for the only place where airtime, height, extra cost and paces are all plausible.
    """
    raw = pointer.deref().get_raw_data()
    words = struct.unpack(f"<{len(raw) // 4}i", raw[: len(raw) // 4 * 4])
    for i in range(9, len(words) - 18):
        airtime, height, extra = words[i : i + 3]
        count = words[i + 14]
        paces = words[i + 15 : i + 15 + count] if 0 <= count <= 4 else (0,)
        if 4 <= airtime <= 8 and height in range(30, 151, 30) and 0 <= extra <= 2 and all(2 <= pace <= 5 for pace in paces):
            return height, airtime, extra
    raise ValueError("no plausible jump in the obstacle's data")


def clears(jump, shapes, triggers, pace, seconds, slope):
    flight = max(5.0, SPEED[pace])
    start = triggers["JumpoffGallop" if pace == "GALLOP" else "JumpoffWTC"] - HORSE_FRONT + seconds * SPEED[pace]
    end, places = jump
    end += ANIMATION_LAG
    for time, front, back in places:
        time += ANIMATION_LAG
        x = start + flight * min(time, end) + SPEED[pace] * max(0.0, time - end)
        y = HORSE_HEIGHT + math.tan(math.radians(slope)) * x
        for legs in (front, back):
            moved = [(a + x, b + y) for a, b in (rotate(*corner, slope) for corner in legs)]
            if any(overlap(moved, shape) for shape in shapes):
                return False
    return True


def reach(pace, extra):
    """The highest and longest jumps a horse makes at a pace, from a weak one to a strong one, as in RideRules.Reach."""
    jumps = {"WALK": [(60, 4)], "TROT": [(60, 4), (90, 4), (120, 4)], "CANTER": [(90, 4), (120, 6), (150, 8)], "GALLOP": [(60, 4), (90, 8)]}[pace]
    return [(height - 30 if extra >= 2 else height, airtime) for height, airtime in jumps]


def flight(task):
    """What becomes of one jump over a fence: the moments that clear it, if any, and what happens otherwise.

    The moments are the clean stretch around the take-off point that holds on every slope, in hundredths
    of a second. A part that is not solid drops when the horse touches it. A solid one makes it fall.
    """
    jump, name, size, fence, pace = task
    _, _, _, shapes, triggers, solid = fence
    clean = [i for i in range(-40, 31) if all(clears(jump, shapes, triggers, pace, i / 100, slope) for slope in SLOPES)]
    low = high = min(clean, key=abs) if clean else 0
    while low - 1 in clean:
        low -= 1
    while high + 1 in clean:
        high += 1
    # A careful rider who misses the stretch does so by a little.
    missed = (low - 5, high + 5) if clean else (0,)
    falls = bool(solid) and not all(clears(jump, solid, triggers, pace, i / 100, 0) for i in missed)
    window = f"{low}:{high}:" if clean else ""
    return name, pace, f"{size[0]}x{size[1]}:{window}{'fall' if falls else 'knock'}"


def main():
    folder = glob.glob(os.path.join(sys.argv[1], "*_Data"))[0]
    files = glob.glob(os.path.join(folder, "*.assets")) + glob.glob(os.path.join(folder, "level*"))
    env = UnityPy.load(os.path.join(folder, "globalgamemanagers"), *(f for f in files if not f.endswith(".resS")))
    jumps = read_jumps(env)
    fences = {name: fence for name, fence in read_fences(env).items() if len(fence[4]) == len(TRIGGERS)}
    tasks = []
    flights = collections.defaultdict(list)
    for name, fence in fences.items():
        if re.search("Bank|JumpUp|Drop", name):
            for pace, text in MEASURED.get(name, {}).items():
                flights[name, pace].append(text)
            continue
        # The game never jumps higher or longer than the fence asks for.
        for pace in SPEED:
            for size in sorted({(min(height, fence[0]), min(airtime, fence[1])) for height, airtime in reach(pace, fence[2])}):
                tasks.append((jumps[size], name, size, fence, pace))
    with multiprocessing.get_context("fork").Pool() as pool:
        for name, pace, text in pool.map(flight, tasks):
            flights[name, pace].append(text)
    target = os.path.join(os.path.dirname(__file__), "..", "src", "Planning", "Fences.tsv")
    with open(target, "w", encoding="utf-8") as file:
        for name, fence in sorted(fences.items()):
            # Where the horse has to be, measured from the fence.
            places = (f"{fence[4][trigger] - HORSE_FRONT:.2f}" for trigger in TRIGGERS)
            paces = (",".join(flights[name, pace]) or "-" for pace in SPEED)
            room = max(x for shape in fence[3] for x, _ in shape) + HORSE_REAR if fence[3] else 1.5
            print(name, "solid" if fence[5] else "loose", *places, f"{room:.2f}", *paces, sep="\t", file=file)
    print(f"{len(fences)} fences, {len(tasks)} jumps")


if __name__ == "__main__":
    main()
