"""Writes the feeds of single deliveries by e-van that the 3D world plays (`--feed noordijk-delivery`, or as a film from
game/world/films/): game/world/feeds/centrum-delivery.json, from the depot to the Centrum and back on the region's
map, and one for each place on the tour (places.py), past its store.

The van takes the quickest way. It slows down for bends and corners, gets going and brakes at an even rate, and stops
at the store to unload. A move has one steady speed, so where the speed changes the script has a move for every second
or two. For a store that takes its goods in at the back (game/world/deliveries.json) it stops in the street just past
the loading bay, long enough for the world to show it backing in and driving out again.

Run it after region.py, places.py and city.py, from any folder: python3 tools/maps/delivery_feed.py [feeds]
"""
import heapq
import json
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
REGION_PATH = os.path.join(ROOT, "game", "content", "maps", "region.json")
WORLD = os.path.join(ROOT, "game", "world")
ROAD_TYPES_PATH = os.path.join(ROOT, "game", "content", "roadTypes.json")

DEPOT, STORE = "depot", "centrum-stop"
GATE = ("havenweg-1", 1000.0)     # the van turns out of the depot's yard here, at this x
START = "07:05"
UNLOADING = 125                   # seconds; the world fits as many roll cages as go into it

# Each place on the tour: where the van comes from and goes to, and the end of the street behind the store at which it
# turns in; points on the map, the nearest node counts.
PLACES = {
    "noordijk": {"from": (0, 0), "in": (0, -250), "to": (-60, -560)},
    "zeeduin": {"from": (0, 0), "in": (-420, -66), "to": (-817, 144)},
    "gembermond": {"from": (38, 301), "in": (-60, 440), "to": (284, 546)},
    "hogedijk": {"from": (0, 0), "in": (-220, -118), "to": (260, -652)},
    "outlet": {"from": (-41, -274), "in": (1300, -900), "to": (-41, -274)},
    "city": {"from": (412, -20), "in": (60, 194), "to": (-326, 402)},
}
PLACE_UNLOADING = 100             # seconds at a back door
INSET = 0.4                       # metres; the world builds a store's back wall this far inside its lot

# Backing into a loading bay: the corner takes 8.5 m of the street, and the van's middle is 1.55 m before its rear axle.
PAST = 8.5 + 1.55 + 1.0           # metres; how far past the loading bay's middle the van stops in the street
BACKWARDS, FORWARDS = 1.25, 2.3   # m/s, on average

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

    def __init__(self, segment, back, line, first=0.0, last=1.0):
        self.segment, self.back = segment, back
        self.points = list(reversed(line)) if back else line
        self.length = sum(math.dist(p, q) for p, q in zip(self.points, self.points[1:]))
        self.first = first        # where on the segment the van joins it, as driven
        self.last = last          # and where it stops

    @property
    def driven(self):
        return self.length * (self.last - self.first)

    def fraction(self, driven):
        """The map's fraction for a share of the segment as driven."""
        return round(1 - driven if self.back else driven, 5)


def speeds(legs, stops):
    """The van's speed at every STEP metres along the legs, standing still at the distances in `stops`."""
    total = sum(leg.driven for leg in legs)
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
        s = start + leg.last * leg.length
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
    total = sum(leg.driven for leg in legs)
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
        end = start + leg.last * leg.length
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
            a, b = leg.fraction((s - start) / leg.length), leg.fraction(leg.last if e >= end - 1e-6 else (e - start) / leg.length)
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


class Roads:
    """A map's segments, to find a way over."""

    def __init__(self, path):
        with open(path, encoding="utf-8") as f:
            self.map = json.load(f)
        self.place = {n["id"]: (n["x"], n["y"]) for n in self.map["nodes"]}
        self.lines, self.near, self.by_id = {}, {}, {}
        for s in self.map["segments"]:
            line = [self.place[s["from"]], *[tuple(b) for b in s.get("bends", [])], self.place[s["to"]]]
            self.lines[s["id"]], self.by_id[s["id"]] = line, s
            seconds = sum(math.dist(p, q) for p, q in zip(line, line[1:])) / top_speed(s)
            self.near.setdefault(s["from"], []).append((seconds, s["to"], s, False))
            if not s.get("oneWay"):
                self.near.setdefault(s["to"], []).append((seconds, s["from"], s, True))

    def node_at(self, point):
        return min(self.place, key=lambda n: (math.dist(self.place[n], point), n))

    def legs(self, start, end):
        return [Leg(s, back, self.lines[s["id"]]) for s, back in quickest(self.near, start, end)]


def write(feed, map_id, there, back, before, unloading, after):
    """The feed: along the legs `there`, standing still before, while and after it unloads, and along the legs `back`."""
    moves = with_lanes(drive(there, 4.0, 0), there)
    last = moves[-1]
    for seconds, motion, doors in ((before, "stopped", False), (unloading, "unloading", True), (after, "stopped", False)):
        moves.append({"segment": last["segment"], "from": last["to"], "to": last["to"], "seconds": seconds, "motion": motion,
                      **({"doorsOpen": True} if doors else {})})
    moves += with_lanes(drive(back, 0.0, None), back)
    save(feed, map_id, moves)
    way = sum(leg.driven for leg in there)
    going = sum(m["seconds"] for m in moves[:moves.index(last) + 1])
    print(f"{feed}: {len(moves)} moves, {way:.0f} m to the store in {going:.0f} s, {sum(m['seconds'] for m in moves):.0f} s in all; stops on {last['segment']} at {last['to']}")


def save(feed, map_id, moves):
    """Writes a feed of one e-van."""
    vehicle = {"id": "tom", "name": "Tom de Vries", "livery": "gemberMarketEVan", "start": START}
    out = ["{", f'  "id": "{feed}",', f'  "map": "{map_id}",', '  "placeholder": true,', '  "vehicles": [', "    {"]
    out += [f'      "{k}": {json.dumps(v)},' for k, v in vehicle.items()]
    out += ['      "moves": [']
    out += ["        " + json.dumps(m, separators=(", ", ": ")) + ("," if i < len(moves) - 1 else "") for i, m in enumerate(moves)]
    out += ["      ]", "    }", "  ]", "}"]
    with open(os.path.join(WORLD, "feeds", feed + ".json"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")


def centrum():
    """From the depot to the Centrum and back."""
    roads = Roads(REGION_PATH)
    # Out of the yard onto the depot's street, on to the node the routes start from, and to the store.
    gate = roads.by_id[GATE[0]]
    line = roads.lines[gate["id"]]
    assert gate["to"] == DEPOT and len(line) == 2, "the depot's street is expected to run straight to the depot's node"
    there = [Leg(gate, False, line, (GATE[1] - line[0][0]) / (line[1][0] - line[0][0]))] + roads.legs(DEPOT, STORE)
    write("centrum-delivery", "region", there, roads.legs(STORE, DEPOT), 8, UNLOADING, 5)


def behind(lot):
    """The frame of a store's back wall: its middle, along it to the right as seen from behind, and away from it."""
    polygon = [tuple(p) for p in lot["polygon"]]
    half = len(polygon) // 2
    front = [sum(p[i] for p in polygon[:half]) / half for i in (0, 1)]
    left, right = polygon[-1], polygon[half]
    middle = [(left[i] + right[i]) / 2 for i in (0, 1)]
    wide = math.dist(left, right)
    u = ((right[0] - left[0]) / wide, (right[1] - left[1]) / wide)
    n = (-u[1], u[0])
    if (middle[0] - front[0]) * n[0] + (middle[1] - front[1]) * n[1] < 0:
        n = (-n[0], -n[1])
    return [middle[i] - n[i] * INSET for i in (0, 1)], (n[1], -n[0]), n


def along(line, point):
    """How far along a line the point nearest to `point` is, and how far away that is."""
    best, run = (math.inf, 0.0), 0.0
    for p, q in zip(line, line[1:]):
        length = math.dist(p, q)
        t = max(0.0, min(1.0, ((point[0] - p[0]) * (q[0] - p[0]) + (point[1] - p[1]) * (q[1] - p[1])) / length ** 2))
        best = min(best, (math.dist(point, (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t)), run + length * t))
        run += length
    return best[1], best[0]


def place(map_id):
    """Past one place's store: in, unloaded, and out again."""
    roads, where = Roads(os.path.join(WORLD, "maps", map_id + ".json")), PLACES[map_id]
    with open(os.path.join(WORLD, "deliveries.json"), encoding="utf-8") as f:
        rule = next(s for s in json.load(f)["stores"] if s["map"] == map_id)
    lot = next(l for l in roads.map["lots"] if l["id"] == rule["lot"])
    before, after = 8, 5
    if rule["kind"] == "frontDoor":
        # Beside the entrance, a little further on, so the doors at the back are in front of it.
        street = roads.by_id[lot["faces"]]
        at = along(roads.lines[street["id"]], [sum(p[i] for p in lot["polygon"]) / len(lot["polygon"]) for i in (0, 1)])[0]
        past = 7.0
    else:
        middle, u, n = behind(lot)
        turn = math.radians(rule.get("facing", 0))
        ahead = [n[i] * math.cos(turn) + u[i] * math.sin(turn) for i in (0, 1)]
        van = [middle[i] + u[i] * rule["van"][0] + n[i] * rule["van"][1] for i in (0, 1)]
        # The first street in front of the van.
        for metres in range(6, 80):
            point = [van[i] + ahead[i] * metres for i in (0, 1)]
            street = min(roads.by_id.values(), key=lambda s: along(roads.lines[s["id"]], point)[1])
            at, away = along(roads.lines[street["id"]], point)
            if away < 0.8:
                break
        else:
            raise AssertionError(f"no street in front of the loading bay in {map_id}")
        past = PAST
        before, after = round(3 + (metres + PAST) / BACKWARDS), round(2.5 + (metres + PAST) / FORWARDS)

    length = sum(math.dist(p, q) for p, q in zip(roads.lines[street["id"]], roads.lines[street["id"]][1:]))
    came = min((street["from"], street["to"]), key=lambda n: math.dist(roads.place[n], where["in"]))
    backwards = came == street["to"]
    assert not (backwards and street.get("oneWay")), f"{street['id']} goes the other way"
    stop = ((length - at if backwards else at) + past) / length
    assert stop < 1 - 1 / length, f"{street['id']} is too short to stop past the loading bay: {stop:.2f}"
    line = roads.lines[street["id"]]
    there = roads.legs(roads.node_at(where["from"]), came) + [Leg(street, backwards, line, 0.0, stop)]
    back = [Leg(street, backwards, line, stop, 1.0)] + roads.legs(street["from"] if backwards else street["to"], roads.node_at(where["to"]))
    write(map_id + "-delivery", map_id, there, back, before, PLACE_UNLOADING, after)


def main():
    for name in sys.argv[1:] or ["centrum", *PLACES]:
        centrum() if name == "centrum" else place(name)


if __name__ == "__main__":
    main()
