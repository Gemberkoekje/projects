"""Writes game/world/feeds/centrum-delivery.json: one delivery by e-van, from the depot to the Centrum and back.

The 3D world plays it (`--feed centrum-delivery`, or as a film, game/world/films/centrum-delivery.json). The van
takes the quickest way on game/content/maps/region.json. It slows down for bends and corners, gets going and brakes
at an even rate, and stops at the store to unload. A move has one steady speed, so where the speed changes the
script has a move for every second or two.

Run it after region.py, from any folder: python3 tools/maps/delivery_feed.py
"""
import heapq
import json
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MAP_PATH = os.path.join(ROOT, "game", "content", "maps", "region.json")
ROAD_TYPES_PATH = os.path.join(ROOT, "game", "content", "roadTypes.json")
FEED = "centrum-delivery"
FEED_PATH = os.path.join(ROOT, "game", "world", "feeds", FEED + ".json")

DEPOT, STORE = "depot", "centrum-stop"
GATE = ("havenweg-1", 1000.0)     # the van turns out of the depot's yard here, at this x
START = "07:05"
UNLOADING = 125                   # seconds; the world fits as many roll cages as go into it

UNDER = 0.94                      # how close to the maximum speed the van drives
ROUNDING = {"oldTown": 6.0, "cityStreet": 9.0, "mainRoad": 10.0, "motorway": 30.0}  # metres before and after a corner
SIDEWAYS = 2.0                    # m/s², the most in a bend
SPEED_UP, SLOW_DOWN = 1.3, 1.7    # m/s²
CHANGE_LANE = 0.4                 # how far along a road with two lanes the van moves over for a left turn
STEP = 1.0                        # metres between the points at which the speed is worked out
PIECE = 1.5                       # seconds, the longest move while the speed changes


def road_type_speeds():
    """The game's maximum speed per road type in km/h, for the roads to which the map gives none of their own."""
    with open(ROAD_TYPES_PATH, encoding="utf-8") as f:
        return {entry["type"]: entry["speed"] for entry in json.load(f)["roadTypes"]}


LIMIT = road_type_speeds()


def top_speed(segment):
    """The van's speed on a straight piece of a segment, in m/s."""
    return (segment.get("speedLimit") or LIMIT[segment["roadType"]]) * UNDER / 3.6


def quickest(near, start, end):
    """The quickest way between two nodes: (segment, whether it is driven backwards)."""
    queue, seen, count = [(0.0, 0, start, [])], set(), 0
    while queue:
        spent, _, node, route = heapq.heappop(queue)
        if node == end:
            return route
        if node not in seen:
            seen.add(node)
            for seconds, other, segment, back in near.get(node, ()):
                count += 1
                heapq.heappush(queue, (spent + seconds, count, other, route + [(segment, back)]))
    raise AssertionError(f"no way from {start} to {end}")


class Leg:
    """A stretch of one segment that the van drives, with its place in the whole drive."""

    def __init__(self, segment, back, line, first=0.0):
        self.segment, self.back = segment, back
        self.points = list(reversed(line)) if back else line
        self.length = sum(math.dist(p, q) for p, q in zip(self.points, self.points[1:]))
        self.first = first        # where on the segment the van joins it, as driven

    def fraction(self, driven):
        """The map's fraction for a share of the segment as driven."""
        return round(1 - driven if self.back else driven, 5)


def speeds(legs, stops):
    """The van's speed at every STEP metres along the legs, standing still at the distances in `stops`."""
    total = sum(leg.length * (1 - leg.first) for leg in legs)
    count = int(total / STEP) + 1
    top = [0.0] * (count + 1)
    corners, s = [], 0.0
    before = None
    for leg in legs:
        start = s - leg.first * leg.length
        for i in range(count + 1):
            if s - STEP <= i * STEP <= start + leg.length + STEP:
                top[i] = max(top[i], top_speed(leg.segment))
        at = start
        for p, q in zip(leg.points, leg.points[1:]):
            direction = math.atan2(q[1] - p[1], q[0] - p[0])
            if before is not None and at >= -1e-6:
                turn = abs((direction - before + math.pi) % (2 * math.pi) - math.pi)
                corners.append((at, turn, ROUNDING[leg.segment["roadType"]]))
            before = direction
            at += math.dist(p, q)
        s = start + leg.length
    for at, turn, rounding in corners:
        if turn < math.radians(6):
            continue
        radius = rounding / math.tan(turn / 2) * 0.8
        slow = max(2.6, math.sqrt(SIDEWAYS * radius))
        for i in range(max(0, int((at - rounding) / STEP)), min(count, int((at + rounding) / STEP) + 1) + 1):
            top[i] = min(top[i], slow)
    for stop in stops:
        top[min(count, round(stop / STEP))] = 0.0
    v = top[:]
    for i in range(1, count + 1):
        v[i] = min(v[i], math.sqrt(v[i - 1] ** 2 + 2 * SPEED_UP * STEP))
    for i in range(count - 1, -1, -1):
        v[i] = min(v[i], math.sqrt(v[i + 1] ** 2 + 2 * SLOW_DOWN * STEP))
    return v


def drive(legs, first_speed, last_speed):
    """The moves for a drive along the legs; a speed of 0 at an end means that the van stands there."""
    total = sum(leg.length * (1 - leg.first) for leg in legs)
    v = speeds(legs, [total] if last_speed == 0 else [])
    if first_speed is not None:
        v[0] = min(v[0], first_speed)
        for i in range(1, len(v)):
            v[i] = min(v[i], math.sqrt(v[i - 1] ** 2 + 2 * SPEED_UP * STEP))

    def speed(s):
        i = min(int(s / STEP), len(v) - 2)
        return v[i] + (v[i + 1] - v[i]) * (s / STEP - i)

    def seconds(a, b):
        # Even acceleration within a small step: distance over the mean speed.
        spent, s = 0.0, a
        while s < b - 1e-9:
            e = min(b, s + 0.25)
            spent += (e - s) / max(0.25, (speed(s) + speed(e)) / 2)
            s = e
        return spent

    moves, s = [], 0.0
    for leg in legs:
        start = s - leg.first * leg.length
        end = start + leg.length
        while s < end - 1e-6:
            # A steady stretch in one move; otherwise a piece of PIECE seconds.
            e = s
            v0 = speed(s)
            while e < end and abs(speed(min(end, e + 1)) - v0) < 0.05:
                e = min(end, e + 1)
            if e - s < 8:
                e = s
                while e < end and seconds(s, e) < PIECE:
                    e = min(end, e + 0.5)
                if end - e < 2:
                    e = end
            a, b = leg.fraction((s - start) / leg.length), leg.fraction(1.0 if e >= end - 1e-6 else (e - start) / leg.length)
            if moves and moves[-1]["segment"] == leg.segment["id"]:
                a = moves[-1]["to"]
            slowing = speed(e) < v0 - 0.4
            moves.append({"segment": leg.segment["id"], "from": a, "to": b, "seconds": round(max(0.1, seconds(s, e)), 2),
                          "motion": "slowing" if slowing else "driving"})
            s = e
        s = end
    return moves


def with_lanes(moves, legs):
    """On a road with two lanes each way: the kerb's lane, and the inner one for a left turn at the end."""
    lanes = {leg.segment["id"]: leg.segment.get("lanesPerDirection", 1) for leg in legs}
    turns = {}
    for leg, following in zip(legs, legs[1:]):
        (ax, ay), (bx, by) = leg.points[-2], leg.points[-1]
        (cx, cy), (dx, dy) = following.points[0], following.points[1]
        cross = (bx - ax) * (dy - cy) - (by - ay) * (dx - cx)
        turns[leg.segment["id"]] = cross < -0.3 * math.dist((ax, ay), (bx, by)) * math.dist((cx, cy), (dx, dy))   # y runs south
    backwards = {leg.segment["id"]: leg.back for leg in legs}
    result = []
    for move in moves:
        if lanes[move["segment"]] == 1 or not turns.get(move["segment"]):
            result.append(move)
            continue
        change = 1 - CHANGE_LANE if backwards[move["segment"]] else CHANGE_LANE
        a, b = move["from"], move["to"]
        if min(a, b) < change < max(a, b):
            share = (change - a) / (b - a)
            result.append({**move, "to": change, "seconds": round(move["seconds"] * share, 2)})
            result.append({**move, "from": change, "seconds": round(move["seconds"] * (1 - share), 2), "lane": 1})
        else:
            result.append({**move, "lane": 1} if (a >= change) != backwards[move["segment"]] else move)
    return result


def main():
    with open(MAP_PATH, encoding="utf-8") as f:
        region = json.load(f)
    place = {n["id"]: (n["x"], n["y"]) for n in region["nodes"]}
    lines, near, by_id = {}, {}, {}
    for s in region["segments"]:
        line = [place[s["from"]], *[tuple(b) for b in s.get("bends", [])], place[s["to"]]]
        lines[s["id"]], by_id[s["id"]] = line, s
        seconds = sum(math.dist(p, q) for p, q in zip(line, line[1:])) / top_speed(s)
        near.setdefault(s["from"], []).append((seconds, s["to"], s, False))
        if not s.get("oneWay"):
            near.setdefault(s["to"], []).append((seconds, s["from"], s, True))

    # Out of the yard onto the depot's street, on to the node the routes start from, and to the store.
    gate = by_id[GATE[0]]
    (ax, _), (bx, _) = lines[gate["id"]][0], lines[gate["id"]][-1]
    assert gate["to"] == DEPOT and len(lines[gate["id"]]) == 2, "the depot's street is expected to run straight to the depot's node"
    joins = (GATE[1] - ax) / (bx - ax)
    there = [Leg(gate, False, lines[gate["id"]], joins)] + [Leg(s, back, lines[s["id"]]) for s, back in quickest(near, DEPOT, STORE)]
    back = [Leg(s, b, lines[s["id"]]) for s, b in quickest(near, STORE, DEPOT)]
    moves = with_lanes(drive(there, 4.0, 0), there)
    last = moves[-1]
    for seconds, motion, doors in ((8, "stopped", False), (UNLOADING, "unloading", True), (5, "stopped", False)):
        moves.append({"segment": last["segment"], "from": last["to"], "to": last["to"], "seconds": seconds, "motion": motion,
                      **({"doorsOpen": True} if doors else {})})
    moves += with_lanes(drive(back, 0.0, None), back)

    vehicle = {"id": "tom", "name": "Tom de Vries", "livery": "gemberMarketEVan", "start": START}
    out = ["{", f'  "id": "{FEED}",', '  "map": "region",', '  "placeholder": true,', '  "vehicles": [', "    {"]
    out += [f'      "{k}": {json.dumps(v)},' for k, v in vehicle.items()]
    out += ['      "moves": [']
    out += ["        " + json.dumps(m, separators=(", ", ": ")) + ("," if i < len(moves) - 1 else "") for i, m in enumerate(moves)]
    out += ["      ]", "    }", "  ]", "}"]
    with open(FEED_PATH, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    way = sum(leg.length * (1 - leg.first) for leg in there)
    going = sum(m["seconds"] for m in moves[:moves.index(last) + 1])
    print(f"{FEED}: {len(moves)} moves, {way:.0f} m to the store in {going:.0f} s, {sum(m['seconds'] for m in moves):.0f} s in all")


if __name__ == "__main__":
    main()
