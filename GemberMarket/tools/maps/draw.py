"""What the map scripts draw with: lines and polygons, water, a street plan that finds its own crossings and blocks, new
streets cut through those blocks, and rows of buildings along the streets.

A script that draws a map (centrum.py, city.py, sizes.py) fills the lists below: nodes, segments, areas, lots and
sites. Coordinates are metres, x east and y south (BUILD_BRIEF §5.8). Only Python's own library, and every random
choice has a fixed seed, so the same script always draws the same map.
"""
import json
import math
import os
import random

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), "..", ".."))

STREET_HALF = 6.0                # centre line to building front on old-town streets
CANAL_HALF = 11.0                # a town canal: 22 m of water
QUAY = 17.0                      # canal centre to quay street centre
MOAT_HALF = 15.0                 # the moat: 30 m of water
HALF_WIDTHS = {"oldTown": STREET_HALF, "cityStreet": 7.0, "mainRoad": 9.5, "motorway": 12.0}

# --- The map being drawn.
nodes = []
node_pos = {}
segments = []
seg_line = {}
areas = []
lots = []
sites = []


def dist(p, q):
    return math.hypot(p[0] - q[0], p[1] - q[1])


def rounded(p):
    return [round(p[0], 1), round(p[1], 1)]


def add_node(node_id, p):
    nodes.append({"id": node_id, "x": round(p[0], 1), "y": round(p[1], 1)})
    node_pos[node_id] = (round(p[0], 1), round(p[1], 1))


def add_segment(seg_id, name, a, b, road, bends=(), one_way=False, bike=False, access=None, lanes=1, speed=0, curve=""):
    s = {"id": seg_id, "name": name, "from": a, "to": b, "roadType": road}
    if lanes != 1:
        s["lanesPerDirection"] = lanes
    if speed:
        s["speedLimit"] = speed
    if curve:
        s["curve"] = curve
    if one_way:
        s["oneWay"] = True
    if bike:
        s["bikeLane"] = True
    if bends:
        s["bends"] = [rounded(p) for p in bends]
    if access:
        s["access"] = access
    segments.append(s)
    seg_line[seg_id] = [node_pos[a]] + [tuple(rounded(p)) for p in bends] + [node_pos[b]]


# --- Lines and polygons.
def box(points, grow=0.0):
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    return (min(xs) - grow, min(ys) - grow, max(xs) + grow, max(ys) + grow)


def in_box(b, p):
    return b[0] <= p[0] <= b[2] and b[1] <= p[1] <= b[3]


def inside(polygon, p):
    """Whether a point is in a polygon (even-odd rule)."""
    result = False
    for i, (x1, y1) in enumerate(polygon):
        x2, y2 = polygon[i - 1]
        if (y1 > p[1]) != (y2 > p[1]) and p[0] < (x2 - x1) * (p[1] - y1) / (y2 - y1) + x1:
            result = not result
    return result


def to_line(line, p):
    """The distance from a point to a polyline."""
    best = math.inf
    for (x1, y1), (x2, y2) in zip(line, line[1:]):
        dx, dy = x2 - x1, y2 - y1
        t = max(0.0, min(1.0, ((p[0] - x1) * dx + (p[1] - y1) * dy) / max(1e-9, dx * dx + dy * dy)))
        best = min(best, dist(p, (x1 + t * dx, y1 + t * dy)))
    return best


def curve(points, step=14.0):
    """A smooth line through points (Catmull-Rom), with a point about every `step` metres."""
    p = [points[0]] + list(points) + [points[-1]]
    line = []
    for a, b, d, e in zip(p, p[1:], p[2:], p[3:]):
        n = max(1, round(dist(b, d) / step))
        for i in range(n):
            t = i / n
            line.append(tuple(0.5 * (2 * b[k] + (d[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * d[k] - e[k]) * t * t
                                     + (3 * b[k] - a[k] - 3 * d[k] + e[k]) * t ** 3) for k in (0, 1)))
    return line + [tuple(points[-1])]


def eased(points, cut=9.0):
    """A line of straight stretches with its corners taken off, `cut` metres from each."""
    line = [points[0]]
    for a, b, d in zip(points, points[1:], points[2:]):
        for end in (a, d):
            l = dist(b, end)
            t = min(cut, l * 0.4) / l
            line.append((b[0] + (end[0] - b[0]) * t, b[1] + (end[1] - b[1]) * t))
    return line + [points[-1]]


def beside(line, offset):
    """The line `offset` metres to the right (x east, y south; negative is left). `offset` may be a function of x."""
    out = []
    for i, p in enumerate(line):
        a, b = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
        first, last = unit(a, p) if i else unit(p, b), unit(p, b) if i < len(line) - 1 else unit(a, p)
        along = unit((0, 0), (first[0] + last[0], first[1] + last[1]))
        d = offset(p[0]) if callable(offset) else offset
        d /= max(0.5, along[0] * first[0] + along[1] * first[1])      # keeps the width round a corner
        out.append((p[0] - along[1] * d, p[1] + along[0] * d))
    return out


def unit(p, q):
    l = max(1e-9, dist(p, q))
    return ((q[0] - p[0]) / l, (q[1] - p[1]) / l)


def crossing(p, q, a, b):
    """Where two stretches cross, as shares (t of pq, u of ab), or None."""
    r, s = (q[0] - p[0], q[1] - p[1]), (b[0] - a[0], b[1] - a[1])
    d = r[0] * s[1] - r[1] * s[0]
    if abs(d) < 1e-9:
        return None
    w = (a[0] - p[0], a[1] - p[1])
    t, u = (w[0] * s[1] - w[1] * s[0]) / d, (w[0] * r[1] - w[1] * r[0]) / d
    return (t, u) if -1e-6 <= t <= 1 + 1e-6 and -1e-6 <= u <= 1 + 1e-6 else None


def length_of(line):
    return sum(dist(p, q) for p, q in zip(line, line[1:]))


def halfway(line):
    """The point halfway along a line, and the direction it runs in there."""
    rest = length_of(line) / 2
    for p, q in zip(line, line[1:]):
        l = dist(p, q)
        if rest <= l:
            break
        rest -= l
    u = unit(p, q)
    return (p[0] + u[0] * rest, p[1] + u[1] * rest), u


def size_of(polygon):
    return abs(sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(polygon, polygon[1:] + polygon[:1]))) / 2


def middle_of(polygon):
    return (sum(p[0] for p in polygon) / len(polygon), sum(p[1] for p in polygon) / len(polygon))


def inset(polygon, distance):
    """A polygon with its sides moved inwards."""
    clockwise = sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(polygon, polygon[1:] + polygon[:1])) > 0
    n = len(polygon)
    out = []
    for i in range(n):
        a, p, b = polygon[i - 1], polygon[i], polygon[(i + 1) % n]
        first, last = unit(a, p), unit(p, b)
        along = unit((0, 0), (first[0] + last[0], first[1] + last[1]))
        d = distance / max(0.35, along[0] * first[0] + along[1] * first[1]) * (1 if clockwise else -1)
        out.append((p[0] - along[1] * d, p[1] + along[0] * d))
    return out


def along(line, share):
    """A point on a two-point line, by share; past the end above 1."""
    p, q = line
    return (p[0] + (q[0] - p[0]) * share, p[1] + (q[1] - p[1]) * share)


def ahead(p, q, metres):
    """A point `metres` past q, coming from p."""
    u = unit(p, q)
    return (q[0] + u[0] * metres, q[1] + u[1] * metres)


def longer(p, q):
    return ahead(p, q, 0.6)


def cells_of(bounds, size):
    return [(x, y) for x in range(math.floor(bounds[0] / size), math.floor(bounds[2] / size) + 1)
            for y in range(math.floor(bounds[1] / size), math.floor(bounds[3] / size) + 1)]


# --- Water: every canal is a middle line with a half width; its mouth shares an edge with the water it runs into.
class Water:
    def __init__(self, area_id, name, line, half):
        self.id, self.name, self.line = area_id, name, line
        self.sides = [beside(line, (lambda x: -half(x)) if callable(half) else -half), beside(line, half)]

    def runs_into(self, other, at_end, loops=False):
        """Ends this water on the side of another: both get the two corners of the mouth, and the edge between. A water
        that `loops` runs into the other at both its ends, so only the half towards this end counts."""
        corners = []
        for side in self.sides:
            order = side if at_end else side[::-1]
            best = None
            for shore in (0, 1):
                bank = other.sides[shore]
                for i, (p, q) in enumerate(zip(order, order[1:])):
                    for j, (a, b) in enumerate(zip(bank, bank[1:])):
                        hit = crossing(p, q, a, b) if not loops or i >= len(order) // 2 else None
                        if hit and (best is None or i + hit[0] < best[0]):
                            best = (i + hit[0], i, shore, j + hit[1], tuple(rounded((p[0] + (q[0] - p[0]) * hit[0], p[1] + (q[1] - p[1]) * hit[0]))))
            assert best, f"{self.id} doesn't reach {other.id}"
            _, i, shore, at, corner = best
            kept = order[:i + 1] + [corner]
            side[:] = kept if at_end else kept[::-1]
            corners.append((shore, at, corner))
        (shore, u0, p0), (same, u1, p1) = sorted(corners, key=lambda k: k[1])
        assert shore == same, f"{self.id} meets both sides of {other.id}"
        bank = other.sides[shore]
        bank[:] = bank[:math.floor(u0) + 1] + [p0, p1] + bank[math.floor(u1) + 1:]

    def polygon(self):
        ring = [tuple(rounded(p)) for p in self.sides[0] + self.sides[1][::-1]]
        return [p for p, q in zip(ring, ring[1:] + ring[:1]) if p != q]


# --- The street plan: lines that cross each other, cut up at every crossing.
class Plan:
    def __init__(self):
        self.lines = []                 # (key, name, road type, points, whether loose ends are cut off)

    def add(self, key, name, road, points, trim=False):
        points = [tuple(p) for p in points]
        if trim:                        # drawn a little too long, so it is sure to meet the street it ends at
            points = [ahead(points[1], points[0], 18)] + points + [ahead(points[-2], points[-1], 18)]
        self.lines.append((key, name, road, points, trim))

    def build(self):
        """The network: vertices, and for each its neighbours with the line that joins them."""
        legs = [(k, i, p, q) for k, line in enumerate(self.lines) for i, (p, q) in enumerate(zip(line[3], line[3][1:]))]
        cuts = {(k, i): [0.0, 1.0] for k, i, _, _ in legs}
        cells = {}
        for n, (_, _, p, q) in enumerate(legs):
            for cell in cells_of((min(p[0], q[0]) - 1, min(p[1], q[1]) - 1, max(p[0], q[0]) + 1, max(p[1], q[1]) + 1), 60):
                cells.setdefault(cell, []).append(n)
        pairs = {(a, b) for members in cells.values() for x, a in enumerate(members) for b in members[x + 1:]}
        for m, n in sorted(pairs):
            (k, i, p, q), (l, j, a, b) = legs[m], legs[n]
            if k == l and abs(i - j) <= 1:
                continue
            # A little longer than drawn, so an end that lies on another line meets it.
            hit = crossing(longer(q, p), longer(p, q), longer(b, a), longer(a, b))
            if hit:
                for key, s, t, share in ((k, i), p, q, hit[0]), ((l, j), a, b, hit[1]):
                    length = dist(s, t)
                    cuts[key].append(min(1.0, max(0.0, (share * (length + 1.2) - 0.6) / length)))
        points, index = [], {}

        def vertex(p):
            x, y = round(p[0] / 2), round(p[1] / 2)
            for near in ((x + dx, y + dy) for dx in (0, -1, 1) for dy in (0, -1, 1)):
                for v in index.get(near, ()):
                    if dist(points[v], p) < 1.3:
                        return v
            points.append((round(p[0], 1), round(p[1], 1)))
            index.setdefault((x, y), []).append(len(points) - 1)
            return len(points) - 1

        joins = {}
        for k, i, p, q in legs:
            chain = [vertex((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t)) for t in sorted(cuts[(k, i)])]
            for a, b in zip(chain, chain[1:]):
                if a != b and b not in joins.setdefault(a, {}):
                    joins[a][b] = k
                    joins.setdefault(b, {})[a] = k
        # The loose ends of lines drawn a little too long.
        loose = [v for v in joins if len(joins[v]) == 1]
        while loose:
            v = loose.pop()
            if len(joins.get(v, ())) != 1:
                continue
            (other, k), = joins[v].items()
            if self.lines[k][4]:
                del joins[v]
                del joins[other][v]
                if len(joins[other]) == 1:
                    loose.append(other)
        return points, joins


def faces(points, joins):
    """The blocks: every piece of ground with streets all round, as polygons."""
    turn = {v: sorted(joins[v], key=lambda w, v=v: math.atan2(points[w][1] - points[v][1], points[w][0] - points[v][0])) for v in joins}
    seen, found = set(), []
    for v in joins:
        for w in joins[v]:
            if (v, w) in seen:
                continue
            ring, a, b = [], v, w
            while (a, b) not in seen:
                seen.add((a, b))
                ring.append(a)
                around = turn[b]
                a, b = b, around[(around.index(a) - 1) % len(around)]
            polygon = [points[k] for k in ring]
            if sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(polygon, polygon[1:] + polygon[:1])) > 0:
                found.append(without_spurs(polygon))
    return found


def without_spurs(ring):
    """A block's outline without the dead ends that stick into it."""
    ring = list(ring)
    k = 0
    while len(ring) > 3 and k < len(ring):
        if ring[k - 1] == ring[(k + 1) % len(ring)]:
            for p in sorted({k, (k + 1) % len(ring)}, reverse=True):
                del ring[p]
            k = max(0, k - 2)
        else:
            k += 1
    return ring


class Cutter:
    """Cuts a neighbourhood into blocks with new streets."""

    def __init__(self, plan, seed):
        self.plan, self.random, self.ends, self.count = plan, random.Random(seed), [], 0

    def cut(self, polygon, at, direction, name, road, bend=0.0, shortest=30.0):
        """A street across a polygon, through a point: the two halves, or None when it doesn't fit."""
        hits = []
        n = len(polygon)
        p, q = (at[0] - direction[0] * 4000, at[1] - direction[1] * 4000), (at[0] + direction[0] * 4000, at[1] + direction[1] * 4000)
        for i in range(n):
            hit = crossing(p, q, polygon[i], polygon[(i + 1) % n])
            if hit and hit[1] < 1 - 1e-6:
                hits.append((hit[0], i, hit[1]))
        hits.sort()
        spans = [(b[0] - a[0], a, b) for a, b in zip(hits, hits[1:])
                 if inside(polygon, tuple(p[k] + (q[k] - p[k]) * (a[0] + b[0]) / 2 for k in (0, 1)))]
        if not spans:
            return None
        ring, ends = list(polygon), []
        for _, i, u in sorted(max(spans)[1:], key=lambda h: (-h[1], -h[2])):
            a, b = polygon[i], polygon[(i + 1) % n]
            point = tuple(rounded((a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u)))
            # Rather a crossroads than two corners a few steps apart.
            near = [e for e in self.ends if dist(e, point) < 17 and to_line(polygon + polygon[:1], e) < 1.0]
            if near:
                point = min(near, key=lambda e: dist(e, point))
                if point not in ring:
                    j = min(range(len(ring)), key=lambda j: to_line([ring[j], ring[(j + 1) % len(ring)]], point))
                    ring.insert(j + 1, point)
            elif point not in ring:
                j = min(range(len(ring)), key=lambda j: to_line([ring[j], ring[(j + 1) % len(ring)]], point))
                ring.insert(j + 1, point)
            ends.append(point)
        a, b = ends
        if dist(a, b) < shortest:
            return None
        side = unit(a, b)
        off = self.random.uniform(-bend, bend)
        line = [a, ((a[0] + b[0]) / 2 - side[1] * off, (a[1] + b[1]) / 2 + side[0] * off), b] if bend else [a, b]
        i, j = ring.index(a), ring.index(b)
        halves = [ring[i:] + ring[:j + 1] if j < i else ring[i:j + 1], ring[j:] + ring[:i + 1] if i < j else ring[j:i + 1]]
        halves = [halves[0] + line[1:-1][::-1], halves[1] + line[1:-1]]
        if min(size_of(h) for h in halves) < 900:
            return None
        self.count += 1
        self.ends += [a, b]
        self.plan.add(f"{'steeg' if road == 'oldTown' else 'straat'}-{self.count}", name, road, eased(line, 14) if bend else line)
        return halves

    def crooked(self, polygon, largest, name, road="oldTown"):
        """Old lanes: halves a block across its long way, a little askew, until the pieces are small enough."""
        if size_of(polygon) < largest * self.random.uniform(0.75, 1.3):
            return [polygon]
        middle = middle_of(polygon)
        xx = sum((p[0] - middle[0]) ** 2 for p in polygon)
        yy = sum((p[1] - middle[1]) ** 2 for p in polygon)
        xy = sum((p[0] - middle[0]) * (p[1] - middle[1]) for p in polygon)
        long_way = 0.5 * math.atan2(2 * xy, xx - yy)
        for _ in range(6):
            across = long_way + math.pi / 2 + self.random.uniform(-0.2, 0.2)
            step = self.random.uniform(-0.12, 0.12) * math.sqrt(size_of(polygon))
            at = (middle[0] + math.cos(long_way) * step, middle[1] + math.sin(long_way) * step)
            halves = self.cut(polygon, at, (math.cos(across), math.sin(across)), name, road, bend=5.0)
            if halves:
                return self.crooked(halves[0], largest, name, road) + self.crooked(halves[1], largest, name, road)
        return [polygon]

    def grid(self, polygon, angle, width, length, name, road="cityStreet", bend=0.0):
        """Straight streets in one direction, `width` apart, with side streets about every `length` metres."""
        a = math.radians(angle)
        along, across = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))

        def extent(axis):
            values = [p[0] * axis[0] + p[1] * axis[1] for p in polygon]
            return min(values), max(values)

        for axis, direction, size, jitter in ((across, along, width, 0.0), (along, across, length, 0.16)):
            lo, hi = extent(axis)
            parts = round((hi - lo) / size)
            if parts < 2:
                continue
            for first in sorted(range(1, parts), key=lambda k: abs(k - parts / 2)):
                value = lo + (hi - lo) * (first + self.random.uniform(-jitter, jitter)) / parts
                other = sum(extent(direction)) / 2
                at = (axis[0] * value + direction[0] * other, axis[1] * value + direction[1] * other)
                halves = self.cut(polygon, at, direction, name, road, bend)
                if halves:
                    return [b for half in halves for b in self.grid(half, angle, width, length, name, road, bend)]
        return [polygon]


def add_streets(plan, named=(), one_way=(), access=None, options=None):
    """The plan as the map's nodes and segments. `named` gives nodes an id of their own, as (id, point) pairs; `one_way`
    lists the lines that may be driven only the way they are drawn; `access` holds for every old-town street; `options`
    adds what a line's segments need, by the line's key or its road type."""
    points, joins = plan.build()
    own = {}
    for node_id, at in named:
        v = min(joins, key=lambda v: dist(points[v], at))
        assert dist(points[v], at) < 3, f"no street passes {node_id}"
        own[v] = node_id

    def corner(v):
        """Where streets meet, where a street gets another name, and where one turns so sharply that rows of houses
        beside it couldn't follow."""
        if v in own or len(joins[v]) != 2 or len({plan.lines[k][1:3] for k in joins[v].values()}) > 1:
            return True
        a, b = (unit(points[v], points[w]) for w in joins[v])
        return a[0] * b[0] + a[1] * b[1] > -0.8

    corners = [v for v in joins if corner(v)]
    numbers = {v: own.get(v, f"k{n + 1}") for n, v in enumerate(sorted(corners, key=lambda v: points[v]))}
    for v in sorted(corners, key=lambda v: points[v]):
        add_node(numbers[v], points[v])
    seen, found = set(), []
    for v in corners:
        for w in joins[v]:
            chain = [v, w]
            while chain[-1] not in numbers:
                a, b = chain[-2:]
                chain.append(next(n for n in joins[b] if n != a))
            key = (min(chain[:2], chain[-1:-3:-1]))
            if tuple(key) in seen:
                continue
            seen.add(tuple(key))
            if chain[0] != chain[-1]:
                found.append((joins[v][w], chain))
    counts = {}
    for k, chain in sorted(found, key=lambda f: (f[0], points[f[1][0]])):
        key, name, road, _, _ = plan.lines[k]
        counts[key] = counts.get(key, 0) + 1
        more = {**(options or {}).get(road, {}), **(options or {}).get(key, {})}
        if key in one_way:
            starts = [length_until(plan.lines[k][3], points[v]) for v in chain[:2]]
            chain = chain if starts[0] < starts[1] else chain[::-1]
            more["one_way"] = True
        if road == "oldTown" and access:
            more["access"] = access
        add_segment(f"{key}-{counts[key]}", name, numbers[chain[0]], numbers[chain[-1]], road, [points[v] for v in chain[1:-1]], bike=road == "mainRoad", **more)


def one_way_streets(keys, share=1.0):
    """Makes narrow streets one-way, neighbours in opposite directions (QUESTIONS.md, Q72), as long as every corner can
    still be reached and left. `keys` are what the lines' keys start with."""
    out, back = {}, {}
    for s in segments:
        out.setdefault(s["from"], set()).add(s["to"])
        back.setdefault(s["to"], set()).add(s["from"])
        if not s.get("oneWay"):
            out.setdefault(s["to"], set()).add(s["from"])
            back.setdefault(s["from"], set()).add(s["to"])

    def reaches_all(ways):
        first = nodes[0]["id"]
        seen, todo = {first}, [first]
        while todo:
            for other in ways.get(todo.pop(), ()):
                if other not in seen:
                    seen.add(other)
                    todo.append(other)
        return len(seen) == len(nodes)

    lines = {}
    for s in segments:
        key = s["id"].rsplit("-", 1)[0]
        if key.startswith(keys) and not s.get("oneWay"):
            lines.setdefault(key, []).append(s)
    pick = random.Random(23)
    turn = {}
    for key, parts in sorted(lines.items(), key=lambda l: (round(halfway(seg_line[l[1][0]["id"]])[0][0] / 60), halfway(seg_line[l[1][0]["id"]])[0][1])):
        if pick.random() > share:
            continue
        # The direction a street runs in, whichever way it was drawn, and every other one the other way.
        u = unit(node_pos[parts[0]["from"]], node_pos[parts[-1]["to"]])
        heading = round(math.degrees(math.atan2(u[1], u[0])) % 180 / 45) % 4
        turn[heading] = not turn.get(heading, False)
        for s in parts:
            a, b = (s["from"], s["to"]) if (u[0] + 0.01 * u[1] > 0) == turn[heading] else (s["to"], s["from"])
            if a not in out.get(b, ()):
                continue
            out[b].discard(a)
            back[a].discard(b)
            if not (reaches_all(out) and reaches_all(back)):
                out[b].add(a)
                back[a].add(b)
                continue
            if a != s["from"]:
                s["from"], s["to"] = a, b
                if "bends" in s:
                    s["bends"].reverse()
                seg_line[s["id"]].reverse()
            s["oneWay"] = True


def length_until(line, p):
    """How far along a line the place nearest to a point is."""
    run, best = 0.0, (math.inf, 0.0)
    for a, b in zip(line, line[1:]):
        l = dist(a, b)
        t = max(0.0, min(1.0, ((p[0] - a[0]) * (b[0] - a[0]) + (p[1] - a[1]) * (b[1] - a[1])) / max(1e-9, l * l)))
        best = min(best, (dist(p, (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)), run + l * t))
        run += l
    return best[1]


# --- Rows of buildings.
class Free:
    """Where a new row of buildings may stand: clear of the lots, streets, water, squares and parks drawn so far."""

    def __init__(self, own, half_widths):
        self.solid = [(box(l["polygon"], 1.0), l["polygon"] + l["polygon"][:1]) for l in lots]
        self.solid += [(box(a["polygon"], 1.0), a["polygon"] + a["polygon"][:1]) for a in areas if a["kind"] in ("water", "square", "park")]
        self.streets = []
        for seg in segments:
            if seg["id"] not in own:
                half = half_widths[seg["roadType"]]
                self.streets.append((box(seg_line[seg["id"]], half), seg_line[seg["id"]], half))

    def __call__(self, p):
        return (not any(in_box(b, p) and (inside(ring, p) or to_line(ring, p) < 1.0) for b, ring in self.solid)
                and not any(in_box(b, p) and to_line(line, p) < half for b, line, half in self.streets))


class QuickFree(Free):
    """Free for a whole city: only looks at what is near."""

    CELL = 24

    def __init__(self):
        self.solid, self.streets, self.full, self.own = {}, {}, set(), ()

    def take(self, polygon):
        ring = [tuple(p) for p in polygon] + [tuple(polygon[0])]
        edges = {}
        for p, q in zip(ring, ring[1:]):
            for cell in cells_of(box([p, q], 1.0), self.CELL):
                edges.setdefault(cell, []).append((p, q))
        for cell, near in edges.items():
            self.solid.setdefault(cell, []).append((ring, near))
        # A cell without any of its edges lies wholly inside or wholly outside.
        for cell in cells_of(box(polygon), self.CELL):
            if cell not in edges and inside(ring[:-1], ((cell[0] + 0.5) * self.CELL, (cell[1] + 0.5) * self.CELL)):
                self.full.add(cell)

    def street(self, seg_id, line, half):
        for p, q in zip(line, line[1:]):
            bounds = box([p, q], half)
            for cell in cells_of(bounds, self.CELL):
                self.streets.setdefault(cell, []).append((bounds, (p, q), half, seg_id))

    def __call__(self, p):
        cell = (math.floor(p[0] / self.CELL), math.floor(p[1] / self.CELL))
        return (cell not in self.full
                and not any(seg != self.own and in_box(b, p) and to_line(leg, p) < half for b, leg, half, seg in self.streets.get(cell, ()))
                and not any(inside(ring, p) or any(to_line(edge, p) < 1.0 for edge in near) for ring, near in self.solid.get(cell, ())))


def rows_beside(line, side, setback, depth, free, shortest=11.0, longest=1e9, gap=0.0, step=1.0):
    """The stretches beside a line where a row of buildings fits, as polygons: front along the line, `setback` from
    it; side +1 is right of the line's direction (x east, y south), -1 left. A long stretch is cut in rows of at
    most `longest` metres with `gap` between them."""
    legs = [(p, q, dist(p, q)) for p, q in zip(line, line[1:]) if dist(p, q) > 0.01]
    total = sum(l for _, _, l in legs)

    def at(d, offset):
        for p, q, l in legs:
            if d <= l or (p, q, l) == legs[-1]:
                ux, uy = (q[0] - p[0]) / l, (q[1] - p[1]) / l
                return (p[0] + ux * d - uy * side * offset, p[1] + uy * d + ux * side * offset)
            d -= l

    offsets = [setback + depth * k / 5 for k in range(6)]
    runs, start = [], None
    count = int(total / step)
    for k in range(count + 2):
        d = k * step
        ok = k <= count and all(free(at(d, o)) for o in offsets)
        if ok and start is None:
            start = d
        elif not ok and start is not None:
            runs.append((start, d - step))
            start = None
    polygons = []
    for d0, d1 in runs:
        pieces = max(1, math.ceil((d1 - d0 + gap) / (longest + gap)))
        size = (d1 - d0 - gap * (pieces - 1)) / pieces
        if size < shortest and pieces > 1:
            pieces -= 1                 # a little over the longest beats dropping the whole row
            size = (d1 - d0 - gap * (pieces - 1)) / pieces
        if size < shortest:
            continue
        for k in range(pieces):
            a = d0 + k * (size + gap)
            n = max(1, math.ceil(size / 6)) if len(legs) > 1 else 1
            ds = [a + size * i / n for i in range(n + 1)]
            polygons.append([rounded(at(d, setback)) for d in ds] + [rounded(at(d, setback + depth)) for d in reversed(ds)])
    return polygons


def place(line, side, setback, depth, middle, width):
    """One lot beside a line, its middle `middle` metres along it."""
    def at(d, offset):
        for p, q in zip(line, line[1:]):
            l = dist(p, q)
            if d <= l:
                break
            d -= l
        u = unit(p, q)
        return rounded((p[0] + u[0] * d - u[1] * side * offset, p[1] + u[1] * d + u[0] * side * offset))

    ds = [middle - width / 2 + width * i / 4 for i in range(5)]
    return [at(d, setback) for d in ds] + [at(d, setback + depth) for d in reversed(ds)]


def add_rows(neighbourhoods, rows, shops, ribbons=None, special=(), first=(), quays="gracht", store="", keep=()):
    """Buildings along every street of the map: rows as each neighbourhood's style has them.

    neighbourhoods: (id, outline, style) for each piece of town.
    rows: by style, the kind of lot, the distance from the street's middle, the depth and how a row is cut up.
    shops: the lines with shops along them in the old town.
    ribbons: where roads outside the neighbourhoods have houses along them: (x, y, radius) by line.
    special: what must stand somewhere in particular: (lot, kind, a point it stands at, setback, depth, width, site).
    first: lots drawn already. quays: what a quay's key contains. store: what a store's site is called.
    keep: ground that stays open, such as a yard or a car park, or a function that gives it once `special` is placed."""
    free, ribbons = QuickFree(), ribbons or {}
    for area in areas:
        if area["kind"] in ("water", "square", "park"):
            free.take(area["polygon"])
    lines = {s["id"]: s for s in segments}
    for seg_id, s in lines.items():
        free.street(seg_id, seg_line[seg_id], HALF_WIDTHS[s["roadType"]])

    def add(lot_id, kind, faces_, polygon, site=""):
        entry = {"id": lot_id, "kind": kind, "faces": faces_}
        if site:
            entry["site"] = site
        entry["polygon"] = polygon
        lots.append(entry)
        free.take(polygon)

    for lot in first:
        lots.append(lot)
        free.take(lot["polygon"])

    # What must stand somewhere in particular comes first.
    for lot_id, kind, at, setback, depth, width, site in special:
        near = min((to_line(line, at), seg) for seg, line in seg_line.items() if length_of(line) > width + 14)[1]
        line = seg_line[near]
        share, best = 0.0, math.inf
        run = 0.0
        for p, q in zip(line, line[1:]):
            l = dist(p, q)
            t = max(0.0, min(1.0, ((at[0] - p[0]) * (q[0] - p[0]) + (at[1] - p[1]) * (q[1] - p[1])) / max(1e-9, l * l)))
            foot = (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t)
            if dist(foot, at) < best:
                best, share, way = dist(foot, at), run + l * t, (p, q)
            run += l
        p, q = way
        side = 1 if (q[0] - p[0]) * (at[1] - p[1]) - (q[1] - p[1]) * (at[0] - p[0]) > 0 else -1
        share = min(max(share, width / 2 + 7), run - width / 2 - 7)
        polygon = place(line, side, setback, depth, share, width)
        add(lot_id, kind, near, polygon, site)
        if site:
            sites.append({"id": site, "kind": "store", "name": store, "node": lines[near]["to"], "lot": lot_id})
    for polygon in keep() if callable(keep) else keep:
        free.take(polygon)

    def style_at(p):
        return next((style for _, block, style in neighbourhoods if style in rows and inside(block, p)), "")

    # Rows of buildings: the quays and the old roads first, so those take the corners.
    def rank(s):
        key = s["id"].rsplit("-", 1)[0]
        order = 0 if quays in key else 1 if key in shops else 2 if s["roadType"] == "mainRoad" else 3
        return (order, -length_of(seg_line[s["id"]]), s["id"])

    pick = random.Random(11)
    for s in sorted(segments, key=rank):
        key, seg = s["id"].rsplit("-", 1)[0], s["id"]
        line = seg_line[seg]
        m, u = halfway(line)
        for side, side_name in ((-1, "links"), (1, "rechts")):
            style = style_at((m[0] - u[1] * side * 16, m[1] + u[0] * side * 16))
            if not style:
                # Between the city and the villages, houses here and there along the old roads.
                if key in ribbons:
                    free.own = seg
                    wanted = lambda p, free=free: any(dist(p, (x, y)) < r for x, y, r in ribbons[key]) and free(p)  # noqa: E731
                    for n, polygon in enumerate(rows_beside(line, side, 15, 10, wanted, shortest=9, longest=13, gap=11, step=1.5)):
                        if pick.random() < 0.72:
                            add(f"lint-{seg}-{side_name}-{n + 1}", "terrace", seg, polygon)
                continue
            kind, setback, depth, extra = rows[style]
            if style == "old":
                kind, depth = ("canalHouse", 16) if quays in key else ("shopWithHomes", 13) if key in shops else pick.choice([("canalHouse", 13), ("shopWithHomes", 12), ("canalHouse", 14)])
            elif style == "tall" and s["roadType"] == "mainRoad":
                kind = "shopWithHomes"
            setback = max(setback, HALF_WIDTHS[s["roadType"]] + (0 if style in ("old", "tall") else 3))
            free.own = seg
            for n, polygon in enumerate(rows_beside(line, side, setback, depth, free, step=1.5, **extra)):
                add(f"rij-{seg}-{side_name}-{n + 1}", kind, seg, polygon)


# --- Writing it down.
def dump(path, head, lists):
    lines = ["{"] + [f'  "{k}": {json.dumps(v, ensure_ascii=False)},' for k, v in head]
    for n, (name, items) in enumerate(lists):
        lines.append(f'  "{name}": [')
        for k, item in enumerate(items):
            lines.append("    " + json.dumps(item, separators=(", ", ": "), ensure_ascii=False) + ("," if k < len(items) - 1 else ""))
        lines.append("  ]" + ("," if n < len(lists) - 1 else ""))
    lines.append("}")
    with open(path, "w", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
