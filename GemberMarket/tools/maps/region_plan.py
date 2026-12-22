"""Draws the larger region round today's map: game/content/maps/region-plan.json.

Today's map (region.json) is the south-east corner of a region of 48 x 32 km. Nothing here is built yet: every place is
an area marked as planned, and the game's traffic doesn't use the planned roads (docs/QUESTIONS.md, Q68 to Q70).
- the west: the sea, a beach with dunes, an island with a ferry, the port in the mouth of the Gember;
- three cities (Gembermond, Lindervoort, Oudewaard), six towns and fifteen villages;
- in between: an airport, malls, factories and greenhouses, a railway;
- hills in the east, and a polder below sea level in the middle;
- motorways and provincial roads that join today's at the nodes named in ROADS. Seven stretches of motorway are narrow
  (a bridge, a junction), so that the way round them is worth taking when it is busy;
- six plots for distribution centres, A to F, each at a junction that measured well.

Coordinates below are kilometres on region.json's origin, x east and y south; the file is in metres. Only Python's own
library, and every random choice has a fixed seed. Run from the GemberMarket folder, after region.py (it reads the
nodes the planned roads join):

    python3 tools/maps/region_plan.py
"""
import json
import math
import os
import random
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import draw as c  # noqa: E402

FRAME = (-34.0, -25.0, 14.0, 7.0)            # the region that is shown
OUTER = (-37.0, -28.0, 17.0, 10.0)           # land, sea and heights go on a little further, for a window of another shape
STEP = 0.25                                  # the heights' grid


def smooth(points, spacing=0.12):
    """A smooth line through the points (Catmull-Rom); the points themselves stay on it exactly."""
    out = [points[0]]
    for i in range(len(points) - 1):
        p0, p1, p2, p3 = points[max(0, i - 1)], points[i], points[i + 1], points[min(len(points) - 1, i + 2)]
        steps = max(1, int(math.dist(p1, p2) / spacing))
        for k in range(1, steps):
            t = k / steps
            out.append(tuple(0.5 * (2 * p1[j] + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t
                                    + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in range(2)))
        out.append(p2)
    return out


def roughen(line, seed, size):
    rng, out = random.Random(seed), [line[0]]
    for a, b in zip(line, line[1:]):
        d = math.dist(a, b)
        o = rng.gauss(0, size * d)
        out += [((a[0] + b[0]) / 2 - (b[1] - a[1]) / d * o, (a[1] + b[1]) / 2 + (b[0] - a[0]) / d * o), b]
    return out


def simplified(line, off):
    """The line without the points that lie within `off` of it (Douglas-Peucker)."""
    if len(line) < 3:
        return list(line)
    k = max(range(1, len(line) - 1), key=lambda i: c.to_line([line[0], line[-1]], line[i]))
    if c.to_line([line[0], line[-1]], line[k]) <= off:
        return [line[0], line[-1]]
    return simplified(line[:k + 1], off)[:-1] + simplified(line[k:], off)


def simplified_ring(ring, off):
    half = len(ring) // 2
    return simplified(ring[:half + 1], off)[:-1] + simplified(ring[half:] + ring[:1], off)[:-1]


def metres(points):
    return [[round(x * 1000), round(y * 1000)] for x, y in points]


# --- The coast, from the south to the north; the mouth of the Gember cuts into it.
COAST = [(-29.6, 8.0), (-28.9, 5.9), (-28.0, 4.6), (-27.5, 3.3), (-28.0, 2.2), (-27.6, 0.4), (-26.9, -1.4), (-26.7, -3.2), (-27.2, -4.6), (-27.8, -5.7), (-27.3, -6.2),
         (-26.2, -5.9), (-24.9, -6.1), (-23.6, -6.7), (-22.3, -7.2), (-21.2, -7.45), (-21.3, -7.85), (-22.6, -7.75), (-23.9, -7.5), (-25.0, -7.7), (-25.7, -8.5), (-25.8, -9.8),
         (-25.2, -11.4), (-25.0, -12.9), (-24.3, -14.3), (-23.7, -15.9), (-22.4, -17.3), (-21.8, -18.6), (-20.3, -19.9), (-19.5, -21.6), (-17.6, -22.9), (-16.7, -24.3), (-15.0, -25.8)]
ISLAND = [(-30.4, -17.2), (-29.4, -17.9), (-28.5, -19.2), (-27.4, -20.3), (-26.2, -21.0), (-25.1, -21.9), (-24.8, -21.3), (-25.7, -20.4), (-26.9, -19.4), (-27.9, -18.3), (-28.8, -17.1), (-29.8, -16.7)]
SHORE = [(-30.4, OUTER[3])] + roughen(roughen(smooth(COAST, 0.6), 1, 0.10), 2, 0.07) + [(-13.4, OUTER[1])]
ISLE = smooth(ISLAND + ISLAND[:1], 0.25)[:-1]
LAND = SHORE + [(OUTER[2], OUTER[1]), (OUTER[2], OUTER[3])]
BEACHES = [[p for p in SHORE if p[1] > -5.6], [p for p in SHORE if p[1] < -8.6], ISLE + ISLE[:1]]

# --- Water: rivers (with their half width at both ends), a canal, lakes.
RIVERS = [
    ("gember-west", "Gember", [(-6.95, -2.4), (-8.4, -2.9), (-10.3, -4.1), (-12.0, -4.3), (-13.9, -5.6), (-15.8, -5.3), (-17.7, -6.7), (-19.5, -6.9), (-21.4, -7.65)], 0.0215, 0.13),
    ("gember-oost", "Gember", [(5.55, -2.9), (6.7, -3.6), (7.3, -5.0), (8.8, -5.6), (9.5, -7.2), (11.2, -7.7), (12.2, -9.1), (14.3, -9.7), (17.0, -10.2)], 0.0215, 0.016),
    ("linder", "Linder", [(17.0, -20.8), (14.3, -20.4), (11.8, -19.3), (9.3, -19.9), (6.6, -18.3), (3.9, -18.8), (1.0, -17.7), (-2.0, -18.3), (-5.2, -17.4), (-8.6, -17.9), (-11.0, -16.4), (-13.2, -16.3), (-15.0, -14.9)], 0.016, 0.04),
]
CANAL = [(-17.2, -13.9), (-19.4, -12.5), (-19.8, -9.4), (-20.6, -7.6)]
LAKES = [("lindermeer", "Lindermeer", (-16.2, -14.2), 1.45, 0.72, 11), ("veenplas", "Veenplas", (-13.9, -13.2), 0.5, 0.32, 5), ("waardplas", "Waardplas", (-17.2, -1.0), 0.55, 0.36, 8)]

# --- Places: id, name, kind, centre, radius, seed.
PLACES = [
    ("gembermond", "Gembermond", "city", (-22.0, -9.7), 1.75, 3),
    ("lindervoort", "Lindervoort", "city", (-9.4, -17.4), 1.85, 14),
    ("oudewaard", "Oudewaard", "city", (-16.3, 3.1), 1.55, 27),
    ("zeeduin", "Zeeduin", "town", (-23.25, -14.5), 0.8, 4),
    ("schelphaven", "Schelphaven", "town", (-26.6, 3.4), 0.75, 9),
    ("nieuwland", "Nieuwland", "town", (-5.6, -11.3), 0.95, 6),
    ("heuvelrode", "Heuvelrode", "town", (9.0, -2.2), 0.8, 21),
    ("sparrendal", "Sparrendal", "town", (5.3, -16.8), 0.75, 12),
    ("hoeven", "Hoeven", "town", (-3.2, 5.3), 0.7, 31),
    ("schelpoog", "Schelpoog", "village", (-27.0, -19.75), 0.32, 2),
    ("zandhoek", "Zandhoek", "village", (-25.6, -2.6), 0.33, 5),
    ("waardkerk", "Waardkerk", "village", (-21.3, 3.7), 0.33, 7),
    ("zuidpolder", "Zuidpolder", "village", (-23.6, 0.4), 0.3, 13),
    ("polderhoek", "Polderhoek", "village", (-10.6, -1.7), 0.32, 15),
    ("hogedijk", "Hoge Dijk", "village", (-9.4, -6.4), 0.32, 18),
    ("meerdijk", "Meerdijk", "village", (-17.6, -11.7), 0.3, 22),
    ("linderzijl", "Linderzijl", "village", (-19.4, -17.6), 0.33, 23),
    ("noorderkoog", "Noorderkoog", "village", (-14.6, -22.0), 0.35, 25),
    ("boskant", "Boskant", "village", (0.4, -14.6), 0.33, 28),
    ("heidedorp", "Heidedorp", "village", (1.9, -21.9), 0.33, 33),
    ("bovenberg", "Bovenberg", "village", (10.4, -13.0), 0.32, 35),
    ("beekdal", "Beekdal", "village", (12.0, -6.6), 0.3, 36),
    ("eikenhorst", "Eikenhorst", "village", (8.7, 4.2), 0.33, 38),
    ("kleinhoeven", "Klein Hoeven", "village", (-9.0, 5.3), 0.3, 41),
]


# --- Sites in between, and the plots for distribution centres: beside a junction, clear of the roads.
def box(cx, cy, w, h, deg=0):
    a = math.radians(deg)
    return [(cx + x * math.cos(a) - y * math.sin(a), cy + x * math.sin(a) + y * math.cos(a)) for x, y in ((-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2))]


SITES = [
    ("airport", "Airport", "airport", [(-12.9, -11.2), (-10.6, -11.6), (-8.9, -9.6), (-9.4, -8.2), (-11.4, -8.0), (-13.3, -9.3)]),
    ("port", "Container port", "industry", [(-26.3, -5.65), (-24.9, -5.85), (-23.5, -6.45), (-23.0, -5.6), (-24.3, -4.9), (-26.2, -4.8)]),
    ("mall-west", "Mega mall", "mall", box(-11.95, -0.3, 1.15, 0.8, 8)),
    ("mall-north", "Outlet centre", "mall", box(1.9, -11.6, 1.0, 0.7, -35)),
    ("mall-coast", "Mega mall", "mall", box(-21.35, -13.8, 1.0, 0.7, 8)),
    ("greenhouses", "Greenhouses", "greenhouses", [(-21.5, -5.4), (-19.6, -5.7), (-18.8, -4.8), (-19.4, -3.2), (-20.6, -2.9), (-21.3, -3.7)]),
    ("food-factories", "Food factories", "industry", box(-18.9, 5.5, 1.3, 0.8, 10)),
]
RUNWAYS = [((-12.7, -9.4), (-9.6, -10.6)), ((-12.2, -10.7), (-10.2, -8.7))]
PLOTS = [
    ("plot-a", "A", "aansluiting-oost", box(6.05, 1.95, 1.0, 0.6, 10)),
    ("plot-b", "B", "k-waard", box(-12.5, 1.75, 0.95, 0.45, 14)),
    ("plot-c", "C", "outlet", box(-0.15, -10.45, 0.95, 0.6, 30)),
    ("plot-d", "D", "gm-noord", box(-18.75, -10.95, 0.95, 0.55, 3)),
    ("plot-e", "E", "zeeduin-a", box(-20.95, -15.25, 0.95, 0.45, -6)),
    ("plot-f", "F", "lv-oost", box(-4.55, -19.1, 0.95, 0.55, 20)),
]

# --- Roads. A string is a node: one of today's (region.json), a place, or one of these.
NODES = {
    "k-waard": (-13.6, 0.75), "waard-w": (-19.3, -0.7), "gm-zuid": (-22.6, -4.2), "gm-oost": (-19.0, -9.3), "gm-noord": (-19.7, -11.6), "lv-west": (-12.9, -19.3),
    "lv-noord": (-9.5, -20.2), "lv-oost": (-5.6, -18.7), "nl-knoop": (-3.0, -13.4), "outlet": (0.8, -10.9), "vliegveld": (-14.2, -9.3), "nl-mid": (-9.9, -13.6), "zeeduin-a": (-20.3, -14.7),
    "rand-z": (-13.0, 7.2), "rand-n": (-10.0, -25.2), "rand-o": (14.2, 0.9), "hoeven-n": (-2.9, 4.4), "zuidkruis": (1.4, 5.0), "heuvel-a": (9.3, 0.45), "luchthaven": (-13.0, -8.9), "ferry": (-23.1, -16.35),
}
ROADS = [
    ("motorway", "Rijksweg", ["rijksweg-west", (-9.6, 2.4), (-11.6, 1.3), "k-waard", (-16.4, 0.35), "waard-w", (-21.5, -2.0), "gm-zuid"]),
    ("motorway", "Kustweg", ["waard-w", (-18.2, -2.5), (-17.7, -4.9), (-18.3, -7.5), "gm-oost", "gm-noord", "zeeduin-a"]),
    ("motorway", "Linderweg", ["lv-west", "lv-noord", (-7.0, -19.9), "lv-oost", (-4.5, -16.4), "nl-knoop", (-1.2, -12.1), "outlet", (2.6, -9.2), "rijksweg-noord"]),
    ("motorway", "Dwarsweg", ["k-waard", (-14.0, -2.6), (-14.4, -5.6), "vliegveld", (-13.4, -11.9), "nl-mid", (-6.4, -14.3), "nl-knoop"]),
    ("motorway", "Zuiderbaan", ["k-waard", (-13.0, 3.4), (-13.5, 5.4), "rand-z"]),
    ("motorway", "Noorderbaan", ["lv-noord", (-10.3, -22.6), "rand-n"]),
    ("motorway", "Heuvelbaan", ["aansluiting-oost", (6.9, 1.15), "heuvel-a", (11.8, 1.3), "rand-o"]),
    ("mainRoad", "Hoevenseweg", ["aansluiting-hoeven", (-2.5, 3.7), "hoeven-n", "hoeven", (-6.0, 5.6), "kleinhoeven", (-12.0, 5.0), "oudewaard"]),
    ("mainRoad", "Zuidkruisweg", ["aansluiting-zuid", (1.35, 4.0), "zuidkruis", (-0.9, 5.4), "hoeven"]),
    ("mainRoad", "Heuvelweg", ["zuidkruis", (4.6, 5.5), "eikenhorst", (9.7, 2.4), "heuvel-a", "heuvelrode", (10.7, -4.2), "beekdal", (12.4, -9.8), "bovenberg", (8.6, -15.5), "sparrendal", (3.6, -19.6), "heidedorp", (-2.6, -21.6),
                               "lv-noord"]),
    ("mainRoad", "Waardweg", ["westerbroek-kerk", (-8.4, 0.3), "polderhoek", (-12.0, -1.5), (-13.1, -0.3), "k-waard"]),
    ("mainRoad", "Hoge Dijkweg", ["polderhoek", (-10.5, -3.9), "hogedijk", (-8.2, -9.0), "nieuwland", "nl-knoop"]),
    ("mainRoad", "Nieuwlandseweg", ["noordijk-west", (-2.0, -7.3), (-3.9, -9.3), "nieuwland"]),
    ("mainRoad", "Boskantseweg", ["noordijk-kerk", (0.5, -8.4), "outlet", (0.2, -12.7), "boskant", (2.7, -15.4), "sparrendal"]),
    ("mainRoad", "Lindervoortseweg", ["boskant", (-1.6, -16.2), "lv-oost", "lindervoort", "lv-noord"]),
    ("mainRoad", "Duinweg", ["k-waard", (-14.6, 2.0), "oudewaard", (-18.8, 3.0), "waardkerk", (-24.0, 4.2), "schelphaven", (-25.8, 1.9), "zuidpolder", (-24.6, -1.3), "zandhoek", (-24.4, -3.7), "gm-zuid"]),
    ("mainRoad", "Mondseweg", ["gm-zuid", (-21.9, -6.1), (-21.0, -7.7), (-21.3, -8.7), "gembermond", "gm-oost"]),
    ("mainRoad", "Zeeduinseweg", ["gembermond", (-23.4, -11.6), "zeeduin", (-22.8, -15.6), "ferry"]),
    ("mainRoad", "Lindermeerweg", ["zeeduin", "zeeduin-a", (-18.0, -16.3), (-15.9, -17.6), "lv-west", (-11.4, -18.6), "lindervoort"]),
    ("mainRoad", "Linderzijlseweg", ["zeeduin", (-21.3, -16.4), "linderzijl", (-17.6, -20.4), "noorderkoog", (-12.4, -21.6), "lv-noord"]),
    ("mainRoad", "Meerdijk", ["gm-noord", "meerdijk", (-15.6, -11.3), "vliegveld"]),
    ("mainRoad", "Luchthavenweg", ["vliegveld", "luchthaven"]),
    ("mainRoad", "Zuiderlaan", ["lindervoort", (-9.7, -15.4), "nl-mid"]),
    # Four roads added after measuring the routes (Q69), so that more places have a second way there.
    ("mainRoad", "Nieuwe Polderweg", ["hogedijk", (-12.4, -7.4), "vliegveld"]),
    ("mainRoad", "Beekdalseweg", ["noordijk-oost", (4.6, -7.6), (8.2, -8.6), "beekdal"]),
    ("mainRoad", "Waardkerkseweg", ["waardkerk", (-20.4, 0.9), "waard-w"]),
    ("mainRoad", "Zeedijkweg", ["meerdijk", (-18.2, -13.6), "zeeduin-a"]),
]
# Narrow stretches of motorway, and provincial roads with two lanes each way (Q69).
NARROW = {("rijksweg-west", "k-waard"), ("k-waard", "waard-w"), ("k-waard", "vliegveld"), ("gm-oost", "gm-noord"), ("lv-oost", "nl-knoop"), ("outlet", "rijksweg-noord"), ("aansluiting-oost", "heuvel-a")}
DUAL = {("polderhoek", "k-waard"), ("polderhoek", "hogedijk"), ("hogedijk", "nieuwland"), ("nieuwland", "nl-knoop"), ("hogedijk", "vliegveld")}
IN_PLACE = 0.75                              # inside a city or town a provincial road is a 50 km/h street; share of the piece that decides

RAILWAYS = [
    ("port-line", [(-25.0, -5.3), (-22.9, -5.35), (-21.75, -6.4)]),
    ("round-line", [(-21.9, -9.2), (-21.3, -8.3), (-21.6, -6.9), (-22.0, -5.0), (-22.2, -2.6), (-20.2, 0.3), (-17.9, 1.9), (-16.0, 2.35), (-13.6, 2.3), (-10.4, 3.0), (-6.6, 3.25), (-2.9, 4.0), (1.4, 3.75), (4.6, 3.35),
                    (6.95, 2.2), (7.8, -0.2), (8.4, -2.0), (8.0, -4.4), (6.9, -8.4), (5.9, -12.6), (5.1, -16.2), (2.4, -17.3), (-1.8, -17.2), (-5.4, -16.7), (-8.9, -16.9), (-10.8, -15.3), (-11.7, -12.8), (-12.2, -10.2),
                    (-13.9, -7.7), (-17.0, -8.1), (-19.6, -8.6), (-21.9, -9.2)]),
    ("coast-line", [(-21.9, -9.2), (-22.9, -11.6), (-23.0, -14.0)]),
]
STATIONS = [(-21.9, -9.2), (-23.0, -14.0), (-16.0, 2.35), (-2.9, 4.0), (1.4, 3.75), (8.4, -2.0), (5.1, -16.2), (-8.9, -16.9), (-12.0, -9.7)]
FERRY = [NODES["ferry"], (-23.3, -16.45), (-25.0, -17.7), (-26.6, -19.3), (-27.0, -19.75)]


# --- Built-up areas. A shape is a wobbly circle, given as a field: how far a point is inside it, in km.
class Blob:
    def __init__(self, centre, radius, seed, rough=0.26, stretch=1.25):
        rng = random.Random(seed)
        turn = rng.random() * math.tau
        self.waves = [(k, rng.random() * math.tau, rough / k ** 0.75 * rng.uniform(0.6, 1.3)) for k in (2, 3, 4, 5, 7, 9)]
        self.centre, self.radius, self.stretch = centre, radius, stretch ** 0.5
        self.cos, self.sin = math.cos(turn), math.sin(turn)
        self.reach = radius * (1 + sum(w for _, _, w in self.waves)) * self.stretch

    def depth(self, x, y):
        x, y = x - self.centre[0], y - self.centre[1]
        if x * x + y * y > (self.reach + 0.5) ** 2:
            return -0.5
        u, v = (x * self.cos + y * self.sin) / self.stretch, (y * self.cos - x * self.sin) * self.stretch
        a = math.atan2(v, u)
        return self.radius * (1 + sum(w * math.sin(k * a + f) for k, f, w in self.waves)) - math.hypot(u, v)

    def ring(self, n=60):
        out = []
        for i in range(n):
            a = i / n * math.tau
            r = self.radius * (1 + sum(w * math.sin(k * a + f) for k, f, w in self.waves))
            x, y = r * math.cos(a) * self.stretch, r * math.sin(a) / self.stretch
            out.append((self.centre[0] + x * self.cos - y * self.sin, self.centre[1] + x * self.sin + y * self.cos))
        return out


def built_up(kind, centre, radius, seed, roads):
    """A place as several shapes: a core and districts that spread along its roads, further on some sides than others."""
    rng = random.Random(seed * 7)
    if kind == "village":
        ribbon = []
        for line in roads:
            near = [p for p in line if math.dist(p, centre) < radius * rng.uniform(1.2, 2.6)]
            ribbon += [Blob(p, 0.11, seed + i, 0.15) for i, p in enumerate(near)]
        return [Blob(centre, radius * 0.62, seed, 0.3)] + ribbon
    shapes = [Blob(centre, radius * 0.72, seed)]
    for line in roads:
        reach = radius * rng.uniform(0.75, 1.55)
        for p in [p for p in line if radius * 0.4 < math.dist(p, centre) < reach][::4]:
            shapes.append(Blob((p[0] + rng.gauss(0, 0.12), p[1] + rng.gauss(0, 0.12)), radius * rng.uniform(0.2, 0.34), seed + len(shapes), 0.3))
    for _ in range(4 if kind == "city" else 1):
        a, r = rng.random() * math.tau, radius * rng.uniform(1.0, 1.5)
        shapes.append(Blob((centre[0] + r * math.cos(a), centre[1] + r * math.sin(a)), radius * rng.uniform(0.18, 0.32), seed + len(shapes), 0.3))
    return shapes


def outlines(field, bounds, step):
    """The rings where a field crosses zero (marching squares), outer rings only."""
    x0, y0, x1, y1 = bounds
    nx, ny = int((x1 - x0) / step) + 2, int((y1 - y0) / step) + 2
    value = [[field(x0 + i * step, y0 + j * step) if 0 < i < nx - 1 and 0 < j < ny - 1 else -1.0 for i in range(nx)] for j in range(ny)]
    follow = {}

    def cut(a, b):
        va, vb = value[a[1]][a[0]], value[b[1]][b[0]]
        t = va / (va - vb)
        return (a, b) if a < b else (b, a), (x0 + (a[0] + (b[0] - a[0]) * t) * step, y0 + (a[1] + (b[1] - a[1]) * t) * step)

    at = {}
    for j in range(ny - 1):
        for i in range(nx - 1):
            corners = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            ins = [value[q][p] > 0 for p, q in corners]
            leave, enter = [], []
            for k in range(4):
                if ins[k] != ins[(k + 1) % 4]:
                    key, p = cut(corners[k], corners[(k + 1) % 4])
                    at[key] = p
                    (leave if ins[k] else enter).append(key)
            # With the inside on the left of the walk, every way out of the shape pairs with a way in.
            for a, b in zip(leave, enter if len(enter) == 1 or ins[0] else enter[1:] + enter[:1]):
                follow[a] = b
    rings = []
    while follow:
        first = next(iter(follow))
        ring, key = [], first
        while key in follow:
            ring.append(at[key])
            key = follow.pop(key)
        rings.append(ring)
    def area(r):
        return sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(r, r[1:] + r[:1])) / 2
    largest = max(rings, key=lambda r: abs(area(r)))
    return [r for r in rings if area(r) * area(largest) > 0 and abs(area(r)) > 0.012]


# --- Heights in metres above the sea; below it in the sea and in the polder.
def noise(seed, cells, octaves=4):
    rng, layers, total = random.Random(seed), [], 0.0
    for o in range(octaves):
        n = cells * 2 ** o
        layers.append((n, 0.5 ** o, [[rng.uniform(-1, 1) for _ in range(n + 2)] for _ in range(n + 2)]))
        total += 0.5 ** o

    def at(x, y):
        value = 0.0
        for n, amp, grid in layers:
            u, v = (x - OUTER[0]) / (OUTER[2] - OUTER[0]) * n, (y - OUTER[1]) / (OUTER[2] - OUTER[0]) * n
            i, j = min(n, max(0, int(u))), min(n, max(0, int(v)))
            s, t = u - i, v - j
            s, t = s * s * (3 - 2 * s), t * t * (3 - 2 * t)
            value += amp * ((grid[j][i] * (1 - s) + grid[j][i + 1] * s) * (1 - t) + (grid[j + 1][i] * (1 - s) + grid[j + 1][i + 1] * s) * t)
        return value / total
    return at


def ramp(v, a, b):
    t = max(0.0, min(1.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


POLDER = [(-20.8, -0.3), (-21.6, -3.0), (-20.4, -5.9), (-18.6, -8.0), (-19.0, -10.4), (-20.0, -12.6), (-18.6, -14.9), (-15.4, -15.6), (-12.7, -14.7), (-11.9, -12.5), (-9.3, -12.2), (-8.0, -9.4),
          (-8.6, -6.9), (-7.9, -4.2), (-9.2, -2.2), (-9.0, -0.5), (-11.6, 0.2), (-13.9, -0.4), (-16.8, -0.9), (-18.6, -1.6)]
RIDGE = smooth([(14.2, 10.5), (13.6, 7.5), (12.3, 4.0), (12.8, 0.0), (11.6, -4.5), (10.0, -9.5), (9.4, -13.5), (8.4, -17.5), (6.2, -21.0), (3.4, -24.0), (2.6, -28.5)], 1.0)


def heights(today):
    n1, n2 = noise(5, 9), noise(8, 26)
    shore, isle = simplified(SHORE, 0.05), ISLE + ISLE[:1]
    valleys = [(smooth(r[2], 0.8), w) for r, w in ((RIVERS[1], 0.95), (RIVERS[2], 1.0))]
    x0, y0, x1, y1 = today
    rows = []
    for j in range(int((OUTER[3] - OUTER[1]) / STEP) + 1):
        row = []
        for i in range(int((OUTER[2] - OUTER[0]) / STEP) + 1):
            x, y = OUTER[0] + i * STEP, OUTER[1] + j * STEP
            on_isle = c.inside(ISLE, (x, y))
            coast, island = c.to_line(shore, (x, y)), c.to_line(isle, (x, y)) if x < -20 else 99.0
            if not on_isle and not c.inside(LAND, (x, y)):
                row.append(-round(min(25.0, 1 + 8.5 * min(coast, island * 1.35))))
                continue
            a, b = n1(x, y), n2(x, y)
            # Dunes behind the beach, but not along the mouth of the river.
            open_coast = 1 - math.exp(-((x + 23.6) ** 2 / 3.4 ** 2 + (y + 6.6) ** 2 / 1.6 ** 2) ** 2)
            dunes = 13 * math.exp(-((island - 0.42) / 0.3) ** 2) * (0.6 + 1.6 * b) if on_isle else 20 * math.exp(-((coast - 0.55) / 0.34) ** 2) * open_coast * (0.75 + 0.9 * b)
            # The hills: a ridge down the east, with the two rivers cutting through it, and a hill by Heidedorp.
            hills = (62 + 34 * math.exp(-((y + 11.5) / 5.5) ** 2) + 26 * a + 14 * b) * math.exp(-(c.to_line(RIDGE, (x, y)) / 2.7) ** 2) if x > -6 else 0.0
            hills += 16 * math.exp(-(((x - 0.2) / 2.6) ** 2 + ((y + 20.6) / 1.9) ** 2)) * (1 + a)
            if hills > 0.5:
                for river, width in valleys:
                    hills *= 1 - 0.9 * math.exp(-(c.to_line(river, (x, y)) / width) ** 2)
            east = ramp(x, 5.15, 8.2)
            hills *= east + (1 - east) * ramp(-y, 9.5, 13.5)
            # The polder in the middle and the west lies below the sea.
            edge = c.to_line(POLDER + POLDER[:1], (x, y))
            low = 0.5 + (edge if c.inside(POLDER, (x, y)) else -edge) / 1.6
            h = 1.6 + 0.6 * a - 4.9 * ramp(low + 0.25 * b, 0.3, 0.75) + max(dunes, 0) + max(hills, 0)
            # Today's map is flat and stays flat.
            away = max(x0 - x, x - x1, y0 - y, y - y1)
            row.append(round(1.0 + (h - 1.0) * ramp(away, 0.05, 1.2), 1))
        rows.append(row)
    return rows


def main():
    with open(os.path.join(c.ROOT, "game", "content", "maps", "region.json"), encoding="utf-8") as f:
        today = json.load(f)
    pos = {n["id"]: (n["x"] / 1000, n["y"] / 1000) for n in today["nodes"]}
    bounds = (min(p[0] for p in pos.values()), min(p[1] for p in pos.values()), max(p[0] for p in pos.values()), max(p[1] for p in pos.values()))
    new = {**NODES, **{i: p for i, _, _, p, _, _ in PLACES}}
    assert not set(new) & set(pos), "a planned node has the id of one of today's"
    pos.update(new)

    # Roads, cut at the nodes they pass.
    roads, lines, used = [], [], set()
    town_like = [(p, r) for _, _, k, p, r, _ in PLACES if k != "village"]
    for kind, name, route in ROADS:
        line = smooth([pos[p] if isinstance(p, str) else p for p in route])
        lines.append(line)
        names = [p for p in route if isinstance(p, str)]
        slug = re.sub("[^a-z0-9]+", "-", name.lower()).strip("-")
        start = 0
        for n, (a, b) in enumerate(zip(names, names[1:]), 1):
            end = line.index(pos[b], start + 1)
            piece = line[start:end + 1]
            start = end
            road = {"id": f"plan-{slug}-{n}", "name": name, "from": a, "to": b, "roadType": kind}
            pair = {(a, b), (b, a)}
            if kind == "motorway":
                road["lanesPerDirection"] = 1 if pair & NARROW else 2
                if pair & NARROW:
                    road["narrow"] = True
            else:
                if pair & DUAL:
                    road["lanesPerDirection"] = 2
                if sum(any(math.dist(p, q) < r for q, r in town_like) for p in piece) < IN_PLACE * len(piece):
                    road["speedLimit"] = 80
            road["bends"] = metres(simplified(piece, 0.008)[1:-1])
            roads.append(road)
            used |= {a, b}
    assert sum("narrow" in r for r in roads) == len(NARROW)
    assert sum(r["roadType"] == "mainRoad" and "lanesPerDirection" in r for r in roads) == len(DUAL)

    # Places: the union of their shapes, less the water and the sea.
    waters = [(smooth(r[2], 0.3), 0.15 if r[0] == "gember-west" else 0.065) for r in (RIVERS[0], RIVERS[2])] + [(CANAL, 0.06)]
    places = []
    for i, name, kind, centre, radius, seed in PLACES:
        near = [line for line in lines if min(math.dist(p, centre) for p in line) < 0.3]
        shapes = built_up(kind, centre, radius, seed, near)
        reach = 2 * radius + 0.6
        wet = [(line, w) for line, w in waters if c.to_line(line, centre) < reach]
        coast = [line for line in (SHORE, ISLE + ISLE[:1]) if c.to_line(line, centre) < reach]

        def field(x, y):
            d = max(s.depth(x, y) for s in shapes)
            if d <= 0:
                return d
            for line, w in wet:
                d = min(d, c.to_line(line, (x, y)) - w)
            for line in coast:
                off = c.to_line(line, (x, y))
                d = min(d, off - 0.05 if c.inside(ISLE, (x, y)) or c.inside(LAND, (x, y)) else -off)
            return d if d != 0 else -1e-9
        rings = outlines(field, (centre[0] - reach, centre[1] - reach, centre[0] + reach, centre[1] + reach), 0.04 if kind == "village" else 0.06)
        core = [] if kind == "village" else metres(simplified_ring(Blob(centre, radius * 0.3, seed + 99, 0.2).ring(), 0.01))
        places.append({"id": i, "name": name, "kind": kind, "node": i, "outlines": [metres(simplified_ring(r, 0.012)) for r in rings], "core": core})

    water = []
    for i, name, line, w0, w1 in RIVERS:
        q = smooth(line, 0.3)
        water.append({"id": i, "name": name, "polygon": metres(river(q, w0, w1))})
    water.append({"id": "canal", "name": "Kanaal", "polygon": metres(river(CANAL, 0.028, 0.028))})
    for i, name, centre, rx, ry, seed in LAKES:
        water.append({"id": i, "name": name, "polygon": metres((centre[0] + (x - centre[0]) * rx, centre[1] + (y - centre[1]) * ry) for x, y in Blob(centre, 1.0, seed, 0.22, 1.0).ring())})

    nodes = [{"id": i, "x": round(p[0] * 1000), "y": round(p[1] * 1000)} for i, p in new.items() if i in used or i == "schelpoog"]
    grid = heights(bounds)
    head = [("id", "region-plan"), ("map", "region"), ("name", "The region round GemberMarket"), ("placeholder", True), ("min", metres([FRAME[:2]])[0]), ("max", metres([FRAME[2:]])[0])]
    lists = [
        ("land", [metres(simplified(SHORE, 0.01) + LAND[-2:]), metres(ISLE)]), ("beaches", [metres(simplified(b, 0.01)) for b in BEACHES]), ("water", water), ("nodes", nodes), ("roads", roads), ("places", places),
        ("sites", [{"id": i, "name": n, "kind": k, "polygon": metres(p)} for i, n, k, p in SITES]), ("runways", [metres(r) for r in RUNWAYS]),
        ("plots", [{"id": i, "name": n, "node": node, "polygon": metres(p)} for i, n, node, p in PLOTS]),
        ("railways", [{"id": i, "line": metres(simplified(smooth(line, 0.15), 0.01))} for i, line in RAILWAYS]), ("stations", metres(STATIONS)),
        ("ferries", [{"id": "schelpoog-ferry", "from": "ferry", "to": "schelpoog", "line": metres(simplified(smooth(FERRY, 0.2), 0.01))}]),
    ]
    out = os.path.join(c.ROOT, "game", "content", "maps", "region-plan.json")
    c.dump(out, head, lists)
    with open(out, encoding="utf-8") as f:
        text = f.read()
    rows = ",\n".join("      " + json.dumps(r, separators=(",", ":")).replace(".0,", ",").replace(".0]", "]") for r in grid)
    corner = json.dumps([round(OUTER[0] * 1000), round(OUTER[1] * 1000)])
    text = text.rstrip()[:-1].rstrip() + f',\n  "heights": {{\n    "origin": {corner},\n    "step": {round(STEP * 1000)},\n    "rows": [\n{rows}\n    ]\n  }}\n}}\n'
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    flat = [h for r in grid for h in r]
    print(f"region-plan.json: {len(nodes)} nodes, {len(roads)} roads, {len(places)} places, {len(PLOTS)} plots, heights {min(flat)} to {max(flat)} m, {len(text) // 1024} KB")


def river(line, w0, w1):
    """A line as a band whose half width goes from w0 to w1, slowly at first so that it joins today's river smoothly."""
    left, right = [], []
    for k, (x, y) in enumerate(line):
        (ax, ay), (bx, by) = line[max(0, k - 1)], line[min(len(line) - 1, k + 1)]
        d = math.hypot(bx - ax, by - ay)
        w = w0 + (w1 - w0) * (k / (len(line) - 1)) ** 1.5
        nx, ny = -(by - ay) / d * w, (bx - ax) / d * w
        left.append((x + nx, y + ny))
        right.append((x - nx, y - ny))
    return left + right[::-1]


main()
