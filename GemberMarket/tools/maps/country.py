"""Draws the country between the places on the film's tour: seven stretches of road, one between every two stops
(QUESTIONS.md, Q66). For each it writes three files in game/world:
- maps/<id>.json: its roads, water and houses, in the game's map format;
- country/<id>.json: what the map format has no words for, such as woods, railways, dikes, mills and ships;
- feeds/<id>-drive.json: the van that drives there.

Where the main roads, rivers, railways and the airport lie comes from the region's map and plan (region.json and
region-plan.json), so a stretch fits where it belongs. The fields, woods, farms, mills and lanes are drawn here:
- old-river: from the Centrum to Noordijk, over the Gember while it is still small, on a brick bridge;
- wood: from Noordijk to the outlet centre, trees up to the road, and a heath with a pool;
- motorway: from the outlet centre to Lindervoort, under the railway and over the Linder;
- bulb-fields: from Lindervoort to Zeeduin, through the growers' fields behind the dunes;
- dunes: from Zeeduin to Gembermond, dunes on one side and the railway along the coast on the other;
- level-crossing: from Gembermond to Hoge Dijk, through a polder below sea level, where the van waits for a train;
- big-river: from Hoge Dijk to the depot, over the Gember where it is wide, on a steel arch bridge.

They are only for looking at: no scenario uses them. They are generated: change this script and run it again from the
GemberMarket folder, after region.py, region_plan.py and centrum.py:

    python3 tools/maps/country.py [stretch ...]

Coordinates are metres, x east and y south, from the middle of the stretch. Heights are metres above the roads, which are
level everywhere: where the country is lower, a road lies on a bank.
"""
import heapq
import json
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import delivery_feed as feeds  # noqa: E402
import draw as c  # noqa: E402
from draw import Plan, beside, curve, dist, inside, length_of, length_until  # noqa: E402

WORLD = os.path.join(c.ROOT, "game", "world")
MAPS = os.path.join(c.ROOT, "game", "content", "maps")

# How far from the middle a stretch's roads go on, and its rivers and railways.
ROADS, BEYOND = 2300, 2900

# The tour's legs, by the nodes where they start and end, and how many kilometres along each one the stretch's middle is.
STOPS = ["depot", "centrum-stop", "noordijk-kerk", "outlet", "lindervoort", "zeeduin", "gembermond", "hogedijk", "depot"]
MIDDLES = {"old-river": (1, 2.75), "wood": (2, 2.25), "motorway": (3, 8.65), "bulb-fields": (4, 11.0), "dunes": (5, 2.2), "level-crossing": (6, 13.5), "big-river": (7, 2.5)}

# How the railway gets up over a road: over so many metres on either side, and so high above it.
CLIMB, OVER = 460, 7.3

# The crossing's bells ring so many seconds before the train is there, and it opens so many after the train has gone.
CLOSES_BEFORE, OPENS_AFTER = 18, 3


# --- The region.
class Region:
    """The roads of the region's map and plan as one network, with the water and the railways."""

    def __init__(self):
        with open(os.path.join(MAPS, "region.json"), encoding="utf-8") as f:
            self.map = json.load(f)
        with open(os.path.join(MAPS, "region-plan.json"), encoding="utf-8") as f:
            self.plan = json.load(f)
        place = {n["id"]: (n["x"], n["y"]) for n in self.map["nodes"] + self.plan["nodes"]}
        self.roads, self.near = {}, {}
        for s in self.map["segments"] + self.plan["roads"]:
            line = [place[s["from"]], *[tuple(b) for b in s.get("bends", [])], place[s["to"]]]
            self.roads[s["id"]] = (s, line)
            seconds = length_of(line) / (s.get("speedLimit") or {"motorway": 100, "oldTown": 30}.get(s["roadType"], 50))
            self.near.setdefault(s["from"], []).append((seconds, s["to"], s["id"]))
            self.near.setdefault(s["to"], []).append((seconds, s["from"], s["id"]))

    def way(self, start, end):
        """The quickest way between two nodes, as one line."""
        queue, seen = [(0.0, start, [])], set()
        while queue:
            spent, node, route = heapq.heappop(queue)
            if node == end:
                break
            if node in seen:
                continue
            seen.add(node)
            for seconds, other, road in self.near.get(node, ()):
                heapq.heappush(queue, (spent + seconds, other, route + [(road, node)]))
        line = []
        for road, came in route:
            s, points = self.roads[road]
            points = points if s["from"] == came else points[::-1]
            line += points[1:] if line else points
        return line


REGION = Region()


def point_at(line, metres):
    for p, q in zip(line, line[1:]):
        length = dist(p, q)
        if metres <= length:
            return (p[0] + (q[0] - p[0]) * metres / length, p[1] + (q[1] - p[1]) * metres / length)
        metres -= length
    return line[-1]


def piece(line, start, end):
    """The part of a line between two distances along it."""
    points, run = [point_at(line, start)], 0.0
    for p, q in zip(line, line[1:]):
        run += dist(p, q)
        if start < run < end:
            points.append(q)
    return points + [point_at(line, end)]


def cut_line(line, half):
    """The part of a line in the square round the middle: the longest one, with a point where it leaves the square."""
    dense = []
    for p, q in zip(line, line[1:]):
        n = max(1, math.ceil(dist(p, q) / 5))
        dense += [((p[0] + (q[0] - p[0]) * i / n, p[1] + (q[1] - p[1]) * i / n), i == 0) for i in range(n)]
    dense.append((line[-1], True))
    runs, run = [], []
    for p, own in dense:
        if max(abs(p[0]), abs(p[1])) <= half:
            run.append((p, own))
        elif run:
            runs.append(run)
            run = []
    runs.append(run)
    best = max(runs, key=len)
    return [p for k, (p, own) in enumerate(best) if own or k in (0, len(best) - 1)]


def cut_polygon(polygon, half):
    """The part of a polygon in the square round the middle."""
    for axis, sign in ((0, 1), (0, -1), (1, 1), (1, -1)):
        out = []
        for i, q in enumerate(polygon):
            p = polygon[i - 1]
            a, b = half - sign * p[axis], half - sign * q[axis]
            if (a >= 0) != (b >= 0):
                t = a / (a - b)
                out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
            if b >= 0:
                out.append(q)
        polygon = out
    return polygon


def crossing_of(line, other):
    """Where two lines cross: how far along each."""
    run = 0.0
    for p, q in zip(line, line[1:]):
        there = 0.0
        for a, b in zip(other, other[1:]):
            hit = c.crossing(p, q, a, b)
            if hit:
                return run + hit[0] * dist(p, q), there + hit[1] * dist(a, b)
            there += dist(a, b)
        run += dist(p, q)
    raise AssertionError("the lines don't cross")


def blob(rng, x, y, wide, high, rough=0.22, turn=0.0, n=26):
    """A round shape with an uneven edge."""
    waves = [(rng.uniform(0, 6.28), rng.uniform(0.3, 1) * rough / k, k) for k in (2, 3, 5, 7)]
    out = []
    for i in range(n):
        a = i / n * 2 * math.pi
        r = 1 + sum(s * math.sin(k * a + p) for p, s, k in waves)
        u, v = wide * r * math.cos(a), high * r * math.sin(a)
        out.append((x + u * math.cos(turn) - v * math.sin(turn), y + u * math.sin(turn) + v * math.cos(turn)))
    return out


def round_all(value):
    """Every number to a tenth of a metre, in lists within lists."""
    if isinstance(value, dict):
        return {k: v if k in ("turn", "speed", "crops", "bulbs", "wild", "gaps", "time") else round_all(v) for k, v in value.items()}
    if isinstance(value, (list, tuple)):
        return [round_all(v) for v in value]
    return round(value, 1) if isinstance(value, float) else value


# --- One stretch.
class Stretch:
    def __init__(self, stretch_id, name, land, water, seed):
        self.id, self.name, self.rng, self.plan, self.options = stretch_id, name, random.Random(seed), Plan(), {}
        self.one_way = []
        leg, km = MIDDLES[stretch_id]
        whole = REGION.way(STOPS[leg], STOPS[leg + 1])
        self.origin = tuple(round(v) for v in point_at(whole, km * 1000))
        self.way = curve(cut_line(self.local(whole), ROADS), 24)
        for things in (c.nodes, c.node_pos, c.segments, c.seg_line, c.areas, c.lots, c.sites):
            things.clear()
        self.rule = {"land": land, "water": water, "pavements": False}
        self.moves = []
        self.van = {}

    def local(self, points):
        return [(p[0] - self.origin[0], p[1] - self.origin[1]) for p in points]

    def add(self, what, *things):
        self.rule.setdefault(what, []).extend(things)

    # --- What the map has.
    def road(self, key, name, road, line, speed=0, lanes=1, one_way=False, bike=False):
        self.plan.add(key, name, road, line)
        self.options[key] = {"speed": speed, "lanes": lanes}
        if one_way:
            self.one_way.append(key)
        if bike:
            self.options[key]["bike"] = True

    def region_road(self, *ids, key, step=24, **how):
        """A road of the region, some of its pieces in a row."""
        line = []
        for road in ids:
            points = self.local(REGION.roads[road][1])
            if line and dist(line[-1], points[0]) > 1:
                points = points[::-1]
                if dist(line[-1], points[0]) > 1:
                    line, points = line[::-1], points[::-1]
                    if dist(line[-1], points[0]) > 1:
                        points = points[::-1]
            line += points[1:] if line else points
        s = REGION.roads[ids[0]][0]
        self.road(key, s["name"], s["roadType"], curve(cut_line(line, ROADS), step), **{"speed": s.get("speedLimit", 0), "lanes": s.get("lanesPerDirection", 1), **how})

    def area(self, area_id, kind, name, polygon):
        c.areas.append({"id": area_id, "kind": kind, "name": name, "polygon": [c.rounded(p) for p in polygon]})

    def river(self, water_id, name):
        source = next(w for w in REGION.plan["water"] + REGION.map["areas"] if w["id"] == water_id)
        polygon = cut_polygon(self.local(source["polygon"]), BEYOND)
        self.area(water_id, "water", name, polygon)
        return polygon

    def railway(self, rail_id):
        line = next(r for r in REGION.plan["railways"] if r["id"] == rail_id)["line"]
        return curve(cut_line(self.local(line), BEYOND), 30)

    # --- What stands in it.
    def mid(self, polygon, x):
        """The middle of a river at an x."""
        ys = [y for y in range(-BEYOND, BEYOND, 3) if inside(polygon, (x, y))]
        return (x, sum(ys) / len(ys))

    def farm(self, x, y, turn, long=False):
        self.add("farms", {"at": [x, y], "turn": round(math.degrees(turn), 1), "kind": "longhouse" if long else "pyramid"})

    def row(self, line, step=15.0, gaps=0.12, kind="mixed"):
        self.add("rows", {"line": line, "step": step, "gaps": gaps, "kind": kind})

    def wood(self, outline, kind="mixed"):
        self.add("woods", {"outline": outline, "kind": kind})

    # --- The van.
    def drive(self, start, end, stop=None, wait=0.0):
        """The van's drive between two places on the way, given in metres along it; it may stop somewhere for a while."""
        roads = feeds.Roads(os.path.join(MAPS_OUT, self.id + ".json"))
        points = [point_at(self.way, m) for m in range(round(start), round(end), 5)]
        legs = []
        for p, q in zip(points, points[1:]):
            middle = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
            heading = c.unit(p, q)

            def fits(s):
                metres, away = feeds.along(roads.lines[s["id"]], middle)
                a, b = point_at(roads.lines[s["id"]], max(0, metres - 2)), point_at(roads.lines[s["id"]], metres + 2)
                same = c.unit(a, b)[0] * heading[0] + c.unit(a, b)[1] * heading[1]
                return away + (100 if abs(same) < 0.9 or (s.get("oneWay") and same < 0) else 0)

            best = min(roads.by_id.values(), key=lambda s: (fits(s), s["id"]))
            if not legs or legs[-1][0] is not best:
                metres = feeds.along(roads.lines[best["id"]], p)[0]
                ahead = feeds.along(roads.lines[best["id"]], q)[0]
                legs.append((best, ahead < metres))
        first, last = feeds.along(roads.lines[legs[0][0]["id"]], points[0])[0], feeds.along(roads.lines[legs[-1][0]["id"]], points[-1])[0]
        chain = []
        for k, (s, back) in enumerate(legs):
            line = roads.lines[s["id"]]
            length = length_of(line)
            a = (length - first if back else first) / length if k == 0 else 0.0
            b = (length - last if back else last) / length if k == len(legs) - 1 else 1.0
            chain.append(feeds.Leg(s, back, line, a, b))
        if stop is None:
            self.moves = feeds.with_lanes(feeds.drive(chain, None, None), chain)
            return
        # Up to the stop, and on again after it.
        at = point_at(self.way, stop)
        k = min(range(len(chain)), key=lambda k: feeds.along(chain[k].points, at)[1])
        share = feeds.along(chain[k].points, at)[0] / chain[k].length
        here = chain[k]
        there = chain[:k] + [feeds.Leg(here.segment, here.back, roads.lines[here.segment["id"]], here.first, share)]
        after = [feeds.Leg(here.segment, here.back, roads.lines[here.segment["id"]], share, here.last)] + chain[k + 1:]
        self.moves = feeds.with_lanes(feeds.drive(there, None, 0), there)
        still = self.moves[-1]
        self.moves.append({"segment": still["segment"], "from": still["to"], "to": still["to"], "seconds": wait, "motion": "stopped"})
        self.moves += feeds.with_lanes(feeds.drive(after, 0.0, None), after)

    def seconds_to(self, metres, start):
        """When the van is somewhere on its way: seconds from the start of its drive."""
        roads = feeds.Roads(os.path.join(MAPS_OUT, self.id + ".json"))
        goal, best, spent = point_at(self.way, metres), (math.inf, 0.0), 0.0
        for move in self.moves:
            line = roads.lines[move["segment"]]
            length = length_of(line)
            for i in range(11):
                p = point_at(line, length * (move["from"] + (move["to"] - move["from"]) * i / 10))
                best = min(best, (dist(p, goal), spent + move["seconds"] * i / 10))
            spent += move["seconds"]
        return best[1]

    def train(self, rail, at, time, speed, cars, backwards=False):
        """A train whose front is `at` metres along a railway at a time, in seconds from when the van sets off. At the
        end of the line, out of sight, it starts again."""
        self.add("trains", {"railway": rail, "at": at, "time": round(time, 1), "speed": speed, "cars": cars, **({"backwards": True} if backwards else {})})

    # --- Writing it down.
    def write_map(self, drive):
        c.add_streets(self.plan, one_way=self.one_way, options={k: {n: v for n, v in o.items() if n != "bike" and v} for k, o in self.options.items()})
        for s in c.segments:
            key = s["id"].rsplit("-", 1)[0]
            s.pop("bikeLane", None)
            if self.options[key].get("bike"):
                s["bikeLane"] = True
        # The strip along the van's road is what the world is built round.
        strip = piece(self.way, *drive)
        self.area("stretch", "rural", self.name, beside(strip[::4] + [strip[-1]], 90) + beside(strip[::4] + [strip[-1]], -90)[::-1])

    def save_map(self):
        c.dump(os.path.join(MAPS_OUT, self.id + ".json"), [("id", self.id), ("name", self.name), ("placeholder", True)],
               [("nodes", c.nodes), ("segments", c.segments), ("areas", c.areas), ("lots", c.lots), ("sites", c.sites)])

    def save(self):
        rule = round_all(self.rule)
        head = [("id", self.id), ("placeholder", True)] + [(k, v) for k, v in rule.items() if not isinstance(v, list)]
        c.dump(os.path.join(WORLD, "country", self.id + ".json"), head, [(k, v) for k, v in rule.items() if isinstance(v, list)] or [("woods", [])])
        feeds.save(self.id + "-drive", self.id, self.moves)
        seconds = sum(m["seconds"] for m in self.moves)
        print(f"{self.id}: {len(c.segments)} segments, {len(c.lots)} lots, {', '.join(f'{len(v)} {k}' for k, v in self.rule.items() if isinstance(v, list))}; the van drives {seconds:.0f} s; middle at {self.origin}")


MAPS_OUT = os.path.join(WORLD, "maps")


def track(line, height):
    """A railway line as [x, y, height of the rails] at every point; `height` may be a function of the distance."""
    out, run = [], 0.0
    for k, p in enumerate(line):
        run += dist(line[k - 1], p) if k else 0
        out.append([p[0], p[1], round(height(run), 2) if callable(height) else height])
    return out


def over(at, low, high):
    """The height of a railway that climbs over a road `at` metres along it and comes down again, without kinks."""
    def height(metres):
        away = min(1.0, max(0.0, (abs(metres - at) - 40) / CLIMB))
        return low + (high - low) * (0.5 + 0.5 * math.cos(math.pi * away))
    return height


# --- A. The old river.
def old_river():
    s = Stretch("old-river", "The old river", 0, -1.3, 11)
    half = length_of(s.way)
    middle = length_until(s.way, (0, 0))
    s.region_road("noordweg-1", "noordweg-2", "noordweg-3", "noordweg-4", key="noordweg", speed=60, bike=True)
    # The edge of Noordwijk, as far as it can be seen: the region's map only has its outline.
    west, east = [(-41, 806), (-150, 794), (-300, 812)], [(-41, 806), (100, 806), (236, 782)]
    s.road("rietstraat", "Rietstraat", "cityStreet", west, speed=30)
    s.road("lisstraat", "Lisstraat", "cityStreet", east, speed=30)
    s.road("biezenstraat", "Biezenstraat", "cityStreet", [(-34, 946), (-180, 930), (-306, 946)], speed=30)
    s.road("zeggestraat", "Zeggestraat", "cityStreet", [(-34, 946), (160, 946), (330, 922)], speed=30)
    s.road("rietdwars", "Rietdwarsstraat", "cityStreet", [(-300, 812), (-306, 946)], speed=30)
    s.road("lisdwars", "Lisdwarsstraat", "cityStreet", [(236, 782), (330, 922)], speed=30)
    gember = s.river("gember", "Gember")
    s.river("gembergracht", "Gembergracht")
    town = [(-344, 780), (-250, 742), (-90, 726), (40, 742), (150, 724), (262, 716), (330, 790), (420, 900), (470, 1040), (420, 1170), (-330, 1170)]
    s.area("noordwijk", "suburb", "Noordwijk", town)
    s.write_map((middle - 460, middle + 520))
    s.rule["pavements"] = True
    c.add_rows([("noordwijk", town, "low")], {"low": ("terrace", 11, 10, {"shortest": 10, "longest": 40, "gap": 8})}, ())
    s.save_map()
    s.rule["fields"] = {"turn": 9.2, "width": 95, "length": 420, "wild": 0.35, "crops": 0.3, "ditch": 2.6}
    s.add("tracks", [(6, -330), (150, -300), (330, -310), (440, -404)], [(-6, 150), (-180, 190), (-300, 176)], [(10, -700), (-230, -690), (-420, -586)])
    s.wood(blob(s.rng, -560, -330, 190, 120))
    s.wood(blob(s.rng, 620, 330, 150, 210, turn=0.4))
    s.wood(blob(s.rng, 900, -900, 260, 120, 0.3, 0.2))
    s.row([(-700, -760), (-560, -480)])
    s.row([(560, 640), (640, 980)])
    s.row(beside(piece(s.way, middle - 640, middle - 130), 12.8), 15, 0.25)
    s.row(beside(piece(s.way, middle + 60, middle + 900), 12.8), 15, 0.25)
    s.farm(470, -430, 0.3)
    s.farm(-345, 172, -0.2)
    s.farm(-450, -610, 0.9, long=True)
    s.add("mills", {"at": [190, 100], "turn": 70})
    # The bridge is too low for the boats, so on either side they go round: up along one bank and back along the other.
    for x, far, at, speed in ((-46, -900, 90, 1.9), (52, 1000, 1890, 1.6)):
        y = curve([s.mid(gember, x + (far - x) * k / 12) for k in range(13)], 20)
        there, back = beside(y, 9), beside(y, -9)[::-1]
        s.add("boats", {"line": there + back + there[:1], "at": at, "time": 40, "speed": speed, "kind": "cutter"})
    s.drive(middle - 900, min(half, middle + 1300))
    s.save()


# --- B. The wood.
def wood():
    s = Stretch("wood", "The wood", 0, -1.3, 23)
    middle = length_until(s.way, (0, 0))
    s.road("boskantseweg", "Boskantseweg", "mainRoad", s.way, speed=80)
    s.area("wandelparkeerplaats", "carPark", "", [(-13, 104), (-86, 92), (-96, 142), (-14, 158)])
    s.write_map((middle - 460, middle + 520))
    s.save_map()
    s.rule["fields"] = {"turn": -20, "width": 130, "length": 300, "wild": 0.35, "crops": 0.45, "ditch": 0}
    s.add("tracks", [(-20, 250), (190, 330), (420, 300), (700, 420), (1100, 380)], [(-28, -60), (-260, -150), (-420, -120), (-640, -260)])
    parts = [(-250, -120, 330, 300, .3), (-560, -330, 300, 170, -.3), (-420, 260, 330, 170, .5), (-700, 60, 210, 190, .2), (210, -160, 260, 300, .1), (520, -360, 330, 200, .4), (470, -60, 260, 150, -.5), (90, 230, 120, 170, .3)]
    for i, (x, y, wide, high, turn) in enumerate(parts):
        s.wood(blob(s.rng, x, y, wide, high, 0.42, turn, 40), "pine" if i in (1, 5, 6) else "mixed")
    s.add("heaths", blob(s.rng, 215, -270, 205, 130, 0.3))
    s.add("ponds", blob(s.rng, 235, -300, 62, 38, 0.25))
    s.add("clearings", blob(s.rng, -440, 130, 120, 80, 0.3))
    s.wood(blob(s.rng, 700, 700, 150, 70, 0.4, 0.5))
    s.wood(blob(s.rng, -160, 700, 90, 50, 0.4, 0.2))
    s.wood(blob(s.rng, -900, -1100, 420, 200, 0.4, 0.2))
    s.wood(blob(s.rng, 800, -1250, 380, 170, 0.4, -0.3), "pine")
    s.farm(470, 480, -0.4, long=True)
    s.farm(-620, 700, 0.2)
    s.row([(150, 620), (330, 960)])
    s.drive(middle - 1000, middle + 1300)
    s.save()


# --- C. The motorway.
def motorway():
    s = Stretch("motorway", "The motorway", -2, -6.4, 37)
    middle = length_until(s.way, (0, 0))
    # Two carriageways, and out of sight a loop at each end, so that whoever drives there can come back.
    apart = 8.6
    there, back = beside(s.way, apart), beside(s.way, -apart)[::-1]
    u, v = c.unit(s.way[-2], s.way[-1]), c.unit(s.way[1], s.way[0])

    def loop(a, b, d):
        end = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        side = (-d[1], d[0])
        return curve([a] + [(end[0] + d[0] * f + side[0] * g, end[1] + d[1] * f + side[1] * g) for f, g in ((35, 16), (70, 34), (110, 26), (124, 0), (110, -26), (70, -34), (35, -16))] + [b], 12)

    s.road("linderweg-noord", "Linderweg", "motorway", there, lanes=2, one_way=True)
    s.road("linderweg-zuid", "Linderweg", "motorway", back, lanes=2, one_way=True)
    s.road("keerlus-noord", "Linderweg", "mainRoad", loop(there[-1], back[0], u), one_way=True)
    s.road("keerlus-zuid", "Linderweg", "mainRoad", loop(back[-1], there[0], v), one_way=True)
    linder = s.river("linder", "Linder")
    s.write_map((middle - 760, middle + 860))
    s.save_map()
    s.rule["fields"] = {"turn": 54.4, "width": 150, "length": 330, "wild": 0.35, "crops": 0.5, "ditch": 3.0}
    s.add("tracks", [(-1100, 560), (-700, 500), (-330, 560), (-140, 520)], [(1100, 620), (760, 560), (560, 640)])
    rail = s.railway("round-line")
    under, at = crossing_of(s.way, rail)
    s.add("railways", {"line": track(rail, over(at, -1.0, OVER)), "over": [[at - 24, at + 24]]})
    wet = [m for m in range(0, int(length_of(s.way)), 2) if inside(linder, point_at(s.way, m))]
    s.add("bridges", *({"line": beside(piece(s.way, wet[0] - 14, wet[-1] + 14), side * (apart + 1.25)), "half": 5.9, "kind": "concrete", "piers": 26} for side in (1, -1)))
    s.wood(blob(s.rng, 640, 90, 170, 90, 0.3, 0.2))
    s.wood(blob(s.rng, -680, -90, 210, 95, 0.3, -0.2))
    s.wood(blob(s.rng, -1100, 900, 300, 130, 0.3, 0.5))
    s.wood(blob(s.rng, 1200, 1000, 300, 150, 0.3, 0.5))
    s.row([(820, -900), (930, -560)])
    s.row([(-900, -900), (-1250, -620)])
    for x, y in ((-820, 820), (-610, 740), (-390, 850)):
        s.add("turbines", {"at": [x, y], "turn": 40})
    s.farm(-360, 640, 0.4)
    s.farm(740, 640, 0.1, long=True)
    s.drive(middle - 1500, middle + 1500)
    passes = s.seconds_to(under, middle - 1500)
    s.train(0, at + 70, passes - 1.5, 33, 6)
    s.train(0, at + 40, passes + 62, 33, 4, backwards=True)
    y = [s.mid(linder, x) for x in range(-1800, 1900, 100)]
    river = length_until(y, point_at(s.way, (wet[0] + wet[-1]) / 2))
    boats = s.seconds_to((wet[0] + wet[-1]) / 2, 0)
    s.add("boats", {"line": y, "at": river + 95, "time": boats, "speed": 3.6, "kind": "barge"}, {"line": y[::-1], "at": length_of(y) - river - 260, "time": boats, "speed": 3.2, "kind": "barge"})
    s.save()


# --- D. The bulb fields.
def bulb_fields():
    s = Stretch("bulb-fields", "The bulb fields", 0, -1.3, 41)
    middle = length_until(s.way, (0, 0))
    s.road("lindermeerweg", "Lindermeerweg", "mainRoad", s.way, speed=80)
    near = [point_at(s.way, length_until(s.way, p)) for p in ((30, -26), (150, -124))]
    s.road("bollenlaan", "Bollenlaan", "cityStreet", curve([near[0], (-120, -190), (-330, -400), (-500, -640), (-760, -900)], 40), speed=60)
    s.road("veenlaan", "Veenlaan", "cityStreet", curve([near[1], (300, 60), (380, 260), (620, 480), (760, 800)], 40), speed=60)
    s.write_map((middle - 480, middle + 560))
    houses = [("bollenlaan", (-250, -330), 330), ("veenlaan", (330, 170), 260)]
    c.add_rows([], {}, (), {key: [(x, y, r)] for key, (x, y), r in houses})
    c.lots[:] = [l for k, l in enumerate(c.lots) if k % 2 == 0]
    s.save_map()
    s.rule["fields"] = {"turn": 51, "width": 84, "length": 300, "wild": 0.35, "crops": 0.12, "bulbs": 0.42, "ditch": 3.4}
    s.farm(-470, -420, 0.7, long=True)
    s.farm(236, 340, 0.4, long=True)
    s.farm(700, 360, 0.6)
    s.add("mills", {"at": [-280, 128], "turn": 100})
    s.row([(-960, 330), (-640, 610)])
    s.wood(blob(s.rng, 700, -640, 130, 80, 0.3))
    s.wood(blob(s.rng, -1000, 1000, 260, 100, 0.3, 0.6))
    s.wood(blob(s.rng, -1150, -300, 220, 110, 0.3, 1.0))
    s.drive(middle - 1100, middle + 1300)
    s.save()


# --- E. The dunes.
def dunes():
    s = Stretch("dunes", "The dunes", 0, -1.3, 53)
    middle = length_until(s.way, (0, 0))
    s.road("zeeduinseweg", "Zeeduinseweg", "mainRoad", s.way, speed=80)
    edge = [(p[0] - 23 - 8 * math.sin(p[1] / 95) - 4 * math.sin(p[1] / 41), p[1]) for p in curve(s.way[::4] + [s.way[-1]], 24)]
    edge = sorted(edge, key=lambda p: p[1])
    s.area("duinen", "dunes", "", [(-1500, edge[0][1]), *edge, (-1500, edge[-1][1])])
    s.write_map((middle - 620, middle + 640))
    s.save_map()
    s.rule["fields"] = {"turn": 2.9, "width": 90, "length": 260, "wild": 0.35, "crops": 0.2, "ditch": 2.6}
    s.add("tracks", [(0, -260), (190, -300), (330, -262)])
    rail = s.railway("coast-line")
    if rail[0][1] > rail[-1][1]:
        rail = rail[::-1]
    s.add("railways", {"line": track(rail, 0.75)})
    for x, y, wide, high in ((-250, -420, 210, 150), (-300, 520, 260, 130), (150, 560, 100, 150)):
        s.wood(blob(s.rng, x, y, wide, high, 0.3), "pine")
    s.wood(blob(s.rng, 900, -300, 260, 160, 0.3), "mixed")
    s.row(beside(piece(s.way, middle - 620, middle - 380), -12), 13, 0.35)
    s.row(beside(piece(s.way, middle + 90, middle + 420), 12), 13, 0.35)
    s.wood(blob(s.rng, 1000, 500, 200, 240, 0.3), "mixed")
    s.add("lighthouses", {"at": [-215, 30], "turn": 0})
    s.farm(330, -300, 0.1)
    s.farm(250, 200, -0.2, long=True)
    s.drive(middle - 1100, middle + 1400)
    beside_it = s.seconds_to(middle + 40, 0)
    at = length_until(rail, point_at(s.way, middle + 40))
    s.train(0, at + 40, beside_it, 34, 6)
    s.train(0, at + 500, beside_it + 60, 34, 4, backwards=True)
    s.save()


# --- F. The level crossing.
def level_crossing():
    s = Stretch("level-crossing", "The level crossing", -2.6, -4, 67)
    middle = length_until(s.way, (0, 0))
    s.region_road("plan-meerdijk-2", "plan-nieuwe-polderweg-1", key="nieuwe-polderweg", speed=80, lanes=2)
    s.write_map((middle - 420, middle + 560))
    s.save_map()
    s.rule["fields"] = {"turn": 35.5, "width": 62, "length": 620, "wild": 0.2, "crops": 0.22, "ditch": 4.0}
    s.add("tracks", [(-330, -430), (-520, -250), (-560, -210)], [(230, 260), (60, 470), (-60, 760), (-40, 1100)])
    rail = s.railway("round-line")
    road, at = crossing_of(s.way, rail)
    s.add("railways", {"line": track(rail, 0.075), "level": [{"at": at, "closesBefore": CLOSES_BEFORE, "opensAfter": OPENS_AFTER}]})
    for x, y in ((-860, 690), (-640, 760), (-400, 850)):
        s.add("turbines", {"at": [x, y], "turn": 65})
    s.farm(-590, -170, 0.6)
    s.farm(135, 505, 0.4)
    s.farm(-110, 830, 0.2, long=True)
    s.row([(300, 400), (130, 610)])
    s.row([(-1200, 200), (-900, 520)])
    s.wood(blob(s.rng, 900, -200, 160, 90, 0.3, 0.6))
    s.wood(blob(s.rng, -1000, -500, 200, 80, 0.3, 0.4))
    # The van stands at the line, before the barrier; the train is there a few seconds later. The van drives on as soon as the barrier is up.
    line, arrives, cars, speed = road - 11, 4.5, 6, 31
    s.drive(middle - 900, middle + 1200, stop=line - 3.2, wait=arrives + (cars * 26.6 / speed) + OPENS_AFTER + 1)
    stands = s.seconds_to(line - 3.2, 0)
    s.train(0, at, stands + arrives, speed, cars)
    s.save()


# --- G. The big river.
def big_river():
    s = Stretch("big-river", "The big river", -4, -7.6, 71)
    middle = length_until(s.way, (0, 0))
    s.road("hoge-dijkweg", "Hoge Dijkweg", "mainRoad", s.way, speed=80, lanes=2)
    gember = s.river("gember-west", "Gember")
    s.write_map((middle - 520, middle + 620))
    s.save_map()
    s.rule["fields"] = {"turn": -16, "width": 100, "length": 300, "wild": 0.35, "crops": 0.3, "ditch": 3.0}
    mid = [s.mid(gember, x) for x in range(-2800, 2801, 40)]

    def wave(x, k):
        return 18 * math.sin(x / 170 + k) + 12 * math.sin(x / 75 + 2 * k)

    north = curve([(x, y - 165 - wave(x, 1)) for x, y in mid[::2]], 25)
    south = curve([(x, y + 150 + wave(x, 4)) for x, y in mid[::2]], 25)
    s.add("basins", {"outline": north + south[::-1], "level": -5.4})
    for line in (north, south):
        s.add("banks", {"line": line, "half": 2.6, "top": -0.02, "slope": 2.6, "path": True})
    for k in range(-14, 15):
        # Groynes keep the river in the middle of its bed.
        for bank in (-1, 1):
            x = k * 130 + (40 if bank > 0 else 0)
            p, q = s.mid(gember, x), s.mid(gember, x + 10)
            u = c.unit(p, q)
            edge = next(m for m in range(0, 200) if not inside(gember, (p[0] - u[1] * bank * m, p[1] + u[0] * bank * m)))
            if min(dist((p[0] - u[1] * bank * edge, p[1] + u[0] * bank * edge), w) for w in s.way) > 70:
                s.add("banks", {"line": [(p[0] - u[1] * bank * m, p[1] + u[0] * bank * m) for m in (edge + 5, edge - 15)], "half": 1.3, "top": -6.7, "slope": 1.4, "stone": True})
    first, last = crossing_of(s.way, north)[0], crossing_of(s.way, south)[0]
    wet = [m for m in range(0, int(length_of(s.way)), 1) if inside(gember, point_at(s.way, m))]
    s.add("bridges", {"line": piece(s.way, first + 3, last - 3), "half": 8.8, "kind": "steelArch", "piers": 24, "arch": [wet[0] - 8 - first - 3, wet[-1] + 8 - first - 3]})
    s.wood(blob(s.rng, -560, -150, 190, 30, 0.3), "willow")
    s.wood(blob(s.rng, 430, 246, 120, 26, 0.3, 0.52), "willow")
    s.add("ponds", blob(s.rng, -640, -6, 80, 18, 0.3), blob(s.rng, 330, 230, 50, 15, 0.3, 0.6))
    for x, y, turn in ((-560, 330, 0.1), (330, 520, 0.4)):
        s.add("orchards", {"at": [x, y], "turn": round(math.degrees(turn), 1), "width": 130, "length": 150})
    s.farm(-230, -270, 0.1)
    s.farm(-290, 330, -0.1, long=True)
    s.farm(480, -200, 0.5)
    s.wood(blob(s.rng, 1000, -900, 260, 120, 0.3, 0.2))
    s.wood(blob(s.rng, -900, 900, 300, 120, 0.3, 0.4))
    s.row([(500, 700), (640, 1040)])
    s.drive(middle - 1000, middle + 1300)
    s.add("boats", *({"line": line, "at": length_until(line, point_at(s.way, (wet[0] + wet[-1]) / 2)) + off, "time": s.seconds_to((wet[0] + wet[-1]) / 2, 0), "speed": speed, "kind": kind}
                     for line, off, speed, kind in ((beside(mid, 14), -70, 3.8, "barge"), (beside(mid, -14)[::-1], -330, 3.1, "barge"), (beside(mid, 14), 420, 3.8, "barge"))))
    s.save()


STRETCHES = {"old-river": old_river, "wood": wood, "motorway": motorway, "bulb-fields": bulb_fields, "dunes": dunes, "level-crossing": level_crossing, "big-river": big_river}


def main():
    os.makedirs(os.path.join(WORLD, "country"), exist_ok=True)
    for name in sys.argv[1:] or STRETCHES:
        STRETCHES[name]()


if __name__ == "__main__":
    main()
