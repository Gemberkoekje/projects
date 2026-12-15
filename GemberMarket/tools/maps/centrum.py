"""Draws the Centrum neighbourhood: game/content/maps/region.json and game/world/feeds/centrum-morning.json.

The old town is laid out as Dutch town centres are: nothing straight (the designer's answer to Q21,
after Delft and Breda). Three irregular rings, roughly concentric and longer north-south than
east-west: the Grote Markt, off the middle; the Gembergracht with a quay on each side; and the
Singelgracht (the old moat) with the Singel along its inside, following the canal at a distance that
varies and widens in the north-west for the Stadspark. Side streets cross the rings at angles that
don't line up, so they kink at every quay, and leave the old town through gates.

This module draws Centrum; `region.py` imports it, draws the rest of the region around it and writes
both JSON files. They are generated: change the scripts and run region.py again, then check the map
with `dotnet run --project src/GemberMarket.Cli -- map-svg region`. Run from the GemberMarket folder:

    python3 tools/maps/region.py

Coordinates are metres, x east and y south (BUILD_BRIEF §5.8). Angles are degrees clockwise from east
as seen on the map (0 east, 90 south, 180 west, 270 north), each measured around its ring's own centre.
"""
import json
import math
import os

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), "..", ".."))
MAP_PATH = os.path.join(ROOT, "game", "content", "maps", "region.json")
FEED_PATH = os.path.join(ROOT, "game", "world", "feeds", "centrum-morning.json")

CX, CY = 320.0, 380.0            # the canal's centre, which the moat shares; the square sits off it
STREET_HALF = 6.0                # centre line to building front on old-town streets
LOT_DEPTH = 18.0                 # a row of buildings, front to back
CANAL_HALF = 11.0                # Gembergracht: 22 m of water
QUAY = 17.0                      # canal centre to quay street centre
MOAT_HALF = 15.0                 # Singelgracht: 30 m of water
SINGEL_IN = 22.0                 # moat centre to the Singel's centre
GATE_OUT = 24.0                  # moat centre to the node just outside a gate
STORE_WIDTH = 30.0
STORE_DEPTH = 22.0
STORE_ANGLE = 28.0               # on the Buitenkade, around the canal's centre


def rad(degrees):
    return math.radians(degrees)


def dist(p, q):
    return math.hypot(p[0] - q[0], p[1] - q[1])


def rounded(p):
    return [round(p[0], 1), round(p[1], 1)]


def stretch(a, ratio, tilt):
    """An ellipse's radius: `ratio` along the long axis, which points at angle `tilt`, and 1 across it."""
    t = rad(a - tilt)
    return 1 / math.sqrt((math.cos(t) / ratio) ** 2 + math.sin(t) ** 2)


def bump(a, centre, width):
    """1 at angle `centre`, falling to nothing about `width` degrees either side."""
    d = (a - centre + 180) % 360 - 180
    return math.exp(-(d / width) ** 2)


def wobble(a, terms):
    t = rad(a)
    return 1 + sum(amp * math.cos(k * t + phase) for k, amp, phase in terms)


class Ring:
    """A closed curve around its own centre: radius(a) at angle a."""

    def __init__(self, centre, radius):
        self.centre = centre
        self.radius = radius

    def point(self, a, offset=0.0):
        t = rad(a)
        r = self.radius(a) + offset
        return (self.centre[0] + r * math.cos(t), self.centre[1] + r * math.sin(t))

    def curve(self, offset=0.0):
        return lambda a: self.point(a, offset)


# The market sits west of the canal's centre: the rings aren't concentric. Both run north-south.
MARKT = Ring((CX - 6, CY + 16), lambda a: 31 * stretch(a, 1.2, 280) * wobble(a, [(2, 0.06, 0.3), (3, 0.06, -1.0)]))
CANAL = Ring((CX, CY), lambda a: 112 * stretch(a, 1.35, 265) * wobble(a, [(1, 0.05, 2.6), (2, 0.04, 1.1), (3, 0.04, -0.4), (5, 0.015, 0.9)]))


def moat_gap(a):
    """Canal centre to moat centre: never less than two blocks of houses, wide in the north-west for the park."""
    return 114 * wobble(a, [(1, 0.06, 0.8), (2, 0.07, -1.9), (3, 0.05, 0.4), (4, 0.03, 2.2), (6, 0.025, -0.5), (9, 0.015, 1.3)]) + 70 * bump(a, 252, 28)


# The moat follows the canal at a varying distance, so it's as irregular as the canal and then some.
MOAT = Ring(CANAL.centre, lambda a: CANAL.radius(a) + moat_gap(a))

RING_ORDER = ["markt", "binnenkade", "buitenkade", "singel"]
STREETS = {"markt": (MARKT, 0.0), "binnenkade": (CANAL, -QUAY), "buitenkade": (CANAL, +QUAY), "singel": (MOAT, -SINGEL_IN)}
RING_NAMES = {"markt": "Grote Markt", "binnenkade": "Binnenkade", "buitenkade": "Buitenkade", "singel": "Singel"}
# One-way quays, as along Dutch canals: the outer quay runs clockwise, the inner one anticlockwise.
ONE_WAY = {"binnenkade": -1, "buitenkade": +1}

# Side streets: the angle where each meets the square, the two quays and the Singel (left out where
# it doesn't reach that ring), and whether it leaves the old town through a gate.
RADIALS = [
    ("oosterstraat", "Oosterstraat", {"markt": 348, "binnenkade": 356, "buitenkade": 358, "singel": 6}, True),
    ("zuiderstraat", "Zuiderstraat", {"markt": 99, "binnenkade": 90, "buitenkade": 88, "singel": 80}, True),
    ("molenstraat", "Molenstraat", {"markt": 182, "binnenkade": 194, "buitenkade": 196, "singel": 187}, True),
    ("kerkstraat", "Kerkstraat", {"markt": 262, "binnenkade": 271, "buitenkade": 273, "singel": 283}, True),
    ("brugstraat", "Brugstraat", {"binnenkade": 318, "buitenkade": 317, "singel": 306}, False),
    ("gasthuissteeg", "Gasthuissteeg", {"buitenkade": 58, "singel": 52}, False),
    ("lange-steeg", "Lange Steeg", {"buitenkade": 140, "singel": 151}, False),
    ("vismarkt", "Vismarkt", {"buitenkade": 228, "singel": 233}, False),
]

OLD_TOWN_ACCESS = {"maxSize": "s", "zeroEmissionOnly": True, "hours": ["07:00-11:00"]}


def on_street(street, a, offset=0.0):
    ring, base = STREETS[street]
    return ring.point(a, base + offset)


def street_curve(street, offset=0.0):
    return lambda a: on_street(street, a, offset)


def arc(curve, a0, a1, step=3.0):
    """Points along a curve from angle a0 to a1 (either way round), ends included."""
    n = max(1, int(math.ceil(abs(a1 - a0) / step)))
    return [curve(a0 + (a1 - a0) * i / n) for i in range(n + 1)]


def narrowest(inner, outer):
    """The smallest distance from the inner street to the outer street, in metres."""
    outer_points = [on_street(outer, a / 2) for a in range(720)]
    return min(min(dist(on_street(inner, a), q) for q in outer_points) for a in range(0, 360, 2))


# Between two ring streets there must be room for a row of buildings on each and a garden between.
ROOM = 2 * (STREET_HALF + LOT_DEPTH) + 6
GAPS = {pair: narrowest(*pair) for pair in (("markt", "binnenkade"), ("buitenkade", "singel"))}
for (inner, outer), gap in GAPS.items():
    assert gap >= ROOM, f"{inner} and {outer} come within {gap:.0f} m; two rows of buildings need {ROOM:.0f} m"

nodes = []
node_pos = {}
segments = []
seg_line = {}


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


# --- Ring nodes: where side streets meet each ring, plus the store's stop on the Buitenkade.
ring_nodes = {ring: [] for ring in RING_ORDER}
for rid, _, angles, _ in RADIALS:
    for ring, a in angles.items():
        ring_nodes[ring].append((a % 360, f"{ring}-{rid}"))
ring_nodes["buitenkade"].append((STORE_ANGLE, "centrum-stop"))
for ring in RING_ORDER:
    ring_nodes[ring].sort()
    for a, node_id in ring_nodes[ring]:
        add_node(node_id, on_street(ring, a))

# --- Ring segments in clockwise order; an anticlockwise one-way ring is drawn the other way round.
for ring in RING_ORDER:
    entries = ring_nodes[ring]
    for i, (a0, n0) in enumerate(entries):
        a1, n1 = entries[(i + 1) % len(entries)]
        if a1 <= a0:
            a1 += 360
        inner = arc(street_curve(ring), a0, a1, step=6.0)[1:-1]
        seg_id = f"{ring}-{i + 1}"
        if ONE_WAY.get(ring) == -1:
            add_segment(seg_id, RING_NAMES[ring], n1, n0, "oldTown", list(reversed(inner)), one_way=True, access=OLD_TOWN_ACCESS)
        else:
            add_segment(seg_id, RING_NAMES[ring], n0, n1, "oldTown", inner, one_way=ring in ONE_WAY, access=OLD_TOWN_ACCESS)

# --- Side streets between rings, then through the gate and out of the old town.
outside = {}
radial_lines = {}
for rid, name, angles, gate in RADIALS:
    present = [ring for ring in RING_ORDER if ring in angles]
    for k in range(len(present) - 1):
        r0, r1 = present[k], present[k + 1]
        add_segment(f"{rid}-{RING_ORDER.index(r0) + 1}", name, f"{r0}-{rid}", f"{r1}-{rid}", "oldTown", access=OLD_TOWN_ACCESS)
        line = (node_pos[f"{r0}-{rid}"], node_pos[f"{r1}-{rid}"])
        radial_lines[(r0, rid, +1)] = line      # cuts the buildings outside ring r0
        radial_lines[(r1, rid, -1)] = line      # cuts the buildings inside ring r1
    if gate:
        add_node(f"{rid}-poort", MOAT.point(angles["singel"], GATE_OUT))
        add_segment(f"{rid}-4", name, f"singel-{rid}", f"{rid}-poort", "oldTown", access=OLD_TOWN_ACCESS)
        outside[rid] = node_pos[f"{rid}-poort"]

# --- Outside the moat: Parkweg on the east, and stubs where S1 joins the rest of the region.
outline = [MOAT.point(a, MOAT_HALF) for a in range(0, 360, 2)]
park_x = round(max(p[0] for p in outline) + 40)
ring_y = round(max(p[1] for p in outline) + 60)
add_node("parkweg-noord", (park_x, round(min(p[1] for p in outline) - 20)))
add_node("parkweg-oosterstraat", (park_x, outside["oosterstraat"][1]))
add_node("park-ring", (park_x, ring_y))
add_segment("oosterstraat-5", "Oosterstraat", "oosterstraat-poort", "parkweg-oosterstraat", "cityStreet")
add_segment("parkweg-1", "Parkweg", "parkweg-noord", "parkweg-oosterstraat", "mainRoad", bike=True)
add_segment("parkweg-2", "Parkweg", "parkweg-oosterstraat", "park-ring", "mainRoad", bike=True)
add_node("zuiderstraat-ring", (outside["zuiderstraat"][0], ring_y))
add_segment("zuiderstraat-5", "Zuiderstraat", "zuiderstraat-poort", "zuiderstraat-ring", "cityStreet")
add_node("molenstraat-west", (outside["molenstraat"][0] - 40, outside["molenstraat"][1]))
add_segment("molenstraat-5", "Molenstraat", "molenstraat-poort", "molenstraat-west", "cityStreet")
add_node("kerkstraat-noord", (outside["kerkstraat"][0], outside["kerkstraat"][1] - 40))
add_segment("kerkstraat-5", "Kerkstraat", "kerkstraat-poort", "kerkstraat-noord", "cityStreet")

# --- Areas: the old town inside the moat, the square, and the two canals in pieces between bridges.
areas = [
    {"id": "centrum", "kind": "oldTown", "name": "Centrum", "polygon": [rounded(p) for p in outline[::2]]},
    {"id": "grote-markt", "kind": "square", "name": "Grote Markt", "polygon": [rounded(MARKT.point(a, -STREET_HALF)) for a in range(0, 360, 10)]},
]


def water_ring(area_id, name, ring, half, cuts):
    cuts = sorted(c % 360 for c in cuts)
    for i, a0 in enumerate(cuts):
        a1 = cuts[(i + 1) % len(cuts)]
        if a1 <= a0:
            a1 += 360
        polygon = arc(ring.curve(-half), a0, a1) + arc(ring.curve(half), a1, a0)
        areas.append({"id": f"{area_id}-{i + 1}", "kind": "water", "name": name, "polygon": [rounded(p) for p in polygon]})


water_ring("gembergracht", "Gembergracht", CANAL, CANAL_HALF,
           [(a["binnenkade"] + a["buitenkade"]) / 2 for _, _, a, _ in RADIALS if "binnenkade" in a])
water_ring("singelgracht", "Singelgracht", MOAT, MOAT_HALF, [a["singel"] for _, _, a, gate in RADIALS if gate])


# --- Lots: rows of buildings along each ring street, stopping short of the side streets that cut them.
def side_of(line, p):
    (x1, y1), (x2, y2) = line
    return ((x2 - x1) * (p[1] - y1) - (y2 - y1) * (p[0] - x1)) / dist((x1, y1), (x2, y2))


def angle_clear_of(line, curve, near, direction, clearance=STREET_HALF + 2):
    """The angle near `near` where the curve is `clearance` metres past the line, going `direction` (+1/-1)."""
    sign = 1 if side_of(line, curve(near + direction * 20)) > 0 else -1
    lo, hi = near - direction * 10, near + direction * 25
    for _ in range(60):
        mid = (lo + hi) / 2
        if sign * side_of(line, curve(mid)) < clearance:
            lo = mid
        else:
            hi = mid
    return (lo + hi) / 2


def store_half_angle():
    ring, base = STREETS["buitenkade"]
    return math.degrees(STORE_WIDTH / 2 / (ring.radius(STORE_ANGLE) + base))


lots = []
# The block between Vismarkt and Kerkstraat, behind the Buitenkade's houses, is a park (as Breda's
# Valkenberg is), so the Singel has no houses there.
PARK_BLOCK = ("vismarkt", "kerkstraat")


def limit(ring, side, node, a, direction, curve):
    """Where a row along `ring` must stop near `node`: clear of the side street, or of the store."""
    line = radial_lines.get((ring, node[len(ring) + 1:], side))
    if line:
        return angle_clear_of(line, curve, a, direction)
    return a + direction * store_half_angle() if node == "centrum-stop" else a


def blocks(ring):
    """Each stretch of a ring street between two nodes: (index, from angle, from node, to angle, to node)."""
    entries = ring_nodes[ring]
    for i, (a0, n0) in enumerate(entries):
        a1, n1 = entries[(i + 1) % len(entries)]
        yield i, a0, n0, (a1 + 360 if a1 <= a0 else a1), n1


def in_park(ring, n0, n1):
    return (n0, n1) == tuple(f"{ring}-{rid}" for rid in PARK_BLOCK)


def row_lots(ring, kind, side, prefix, skip_park=False):
    """Building rows along a ring street; side +1 builds outside the street, -1 inside it."""
    front = street_curve(ring, side * STREET_HALF)
    back = street_curve(ring, side * (STREET_HALF + LOT_DEPTH))
    for i, a0, n0, a1, n1 in blocks(ring):
        if skip_park and in_park(ring, n0, n1):
            continue
        f0, b0 = limit(ring, side, n0, a0, +1, front), limit(ring, side, n0, a0, +1, back)
        f1, b1 = limit(ring, side, n1, a1, -1, front), limit(ring, side, n1, a1, -1, back)
        if f1 - f0 < 3 or b1 - b0 < 3:
            continue
        polygon = arc(front, f0, f1) + arc(back, b1, b0)
        lots.append({"id": f"{prefix}-{i + 1}", "kind": kind, "faces": f"{ring}-{i + 1}", "polygon": [rounded(p) for p in polygon]})


def park_polygon():
    """From the back of the Buitenkade's houses to the Singel, between the two side streets."""
    outer_back = street_curve("buitenkade", STREET_HALF + LOT_DEPTH)
    singel_edge = street_curve("singel", -STREET_HALF)
    _, a0, n0, a1, n1 = next(b for b in blocks("buitenkade") if in_park("buitenkade", b[2], b[4]))
    _, s0, m0, s1, m1 = next(b for b in blocks("singel") if in_park("singel", b[2], b[4]))
    q0, q1 = limit("buitenkade", +1, n0, a0, +1, outer_back), limit("buitenkade", +1, n1, a1, -1, outer_back)
    t0, t1 = limit("singel", -1, m0, s0, +1, singel_edge), limit("singel", -1, m1, s1, -1, singel_edge)
    return arc(outer_back, q0, q1) + arc(singel_edge, t1, t0)


row_lots("markt", "shopWithHomes", +1, "markt")
row_lots("binnenkade", "canalHouse", -1, "binnenkade")
row_lots("buitenkade", "canalHouse", +1, "buitenkade")
row_lots("singel", "terrace", -1, "singel", skip_park=True)
areas.append({"id": "stadspark", "kind": "park", "name": "Stadspark", "polygon": [rounded(p) for p in park_polygon()]})

# The store: on the Buitenkade's outer side, facing the quay segment that ends at its stop.
store_seg = next(s["id"] for s in segments if s["to"] == "centrum-stop")
half = store_half_angle()
store_polygon = (arc(street_curve("buitenkade", STREET_HALF), STORE_ANGLE - half, STORE_ANGLE + half)
                 + arc(street_curve("buitenkade", STREET_HALF + STORE_DEPTH), STORE_ANGLE + half, STORE_ANGLE - half))
lots.append({"id": "centrum", "kind": "store", "faces": store_seg, "site": "centrum", "polygon": [rounded(p) for p in store_polygon]})
sites = [{"id": "centrum", "kind": "store", "name": "GemberMarket Centrum", "node": "centrum-stop", "lot": "centrum"}]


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


def write_files():
    """Writes region.json with everything drawn so far, then the centrum-morning feed."""
    dump(MAP_PATH, [("id", "region"), ("name", "GemberMarket region"), ("placeholder", True)],
         [("nodes", nodes), ("segments", segments), ("areas", areas), ("lots", lots), ("sites", sites)])

    # --- The scripted feed: Tom's e-van delivers to Centrum along the canal; Sanne drives up Parkweg; Kevin and
    # Dewi pass each other on the Ringweg. It stands in for the simulation (BUILD_BRIEF §2) until J1, so it also
    # gives every road around the old town its traffic.
    SPEED = {"oldTown": 5.5, "cityStreet": 8.0, "mainRoad": 11.0}
    SLOWING = 0.5                # a slowing move's share of the road's pace
    by_id = {s["id"]: s for s in segments}


    def length(seg_id):
        line = seg_line[seg_id]
        return sum(dist(line[i], line[i + 1]) for i in range(len(line) - 1))


    def drive(seg_id, reverse=False, motion="driving", part=(0.0, 1.0), pace=1.0):
        a, b = part
        frm, to = (1 - a, 1 - b) if reverse else (a, b)
        if motion == "slowing":
            pace *= SLOWING
        seconds = max(1, round(length(seg_id) * (b - a) / (SPEED[by_id[seg_id]["roadType"]] * pace)))
        return {"segment": seg_id, "from": round(frm, 3), "to": round(to, 3), "seconds": seconds, "motion": motion}


    def wait(seg_id, at, seconds, motion, doors=False):
        move = {"segment": seg_id, "from": at, "to": at, "seconds": seconds, "motion": motion}
        if doors:
            move["doorsOpen"] = True
        return move


    after_store = next(s["id"] for s in segments if s["from"] == "centrum-stop")
    gasthuis_singel = next(s["id"] for s in segments if s["to"] == "singel-gasthuissteeg" and s["name"] == "Singel")
    # Into town through the Oosterpoort; on the Oosterstraat Tom brakes and waits at the line to zip in with the
    # Buitenkade's traffic where the two meet, then brakes to a stop at the store. He waits again at the Parkweg on
    # the way out. Both waits are at the junction's line: the world stops its traffic a few metres short of the node.
    tom = [
        drive("parkweg-2", reverse=True),
        drive("oosterstraat-5", reverse=True, part=(0.0, 0.7)),
        drive("oosterstraat-5", reverse=True, motion="slowing", part=(0.7, 1.0)),
        drive("oosterstraat-4", reverse=True),
        drive("oosterstraat-3", reverse=True, part=(0.0, 0.62)),
        drive("oosterstraat-3", reverse=True, motion="slowing", part=(0.62, 0.92)),
        wait("oosterstraat-3", 0.08, 12, "queuing"),
        drive("oosterstraat-3", reverse=True, part=(0.92, 1.0), pace=0.6),
        drive(store_seg, part=(0.0, 0.7)),
        drive(store_seg, motion="slowing", part=(0.7, 1.0)),
        wait(store_seg, 1, 8, "stopped"),
        wait(store_seg, 1, 240, "unloading", doors=True),
        wait(store_seg, 1, 6, "stopped"),
        drive(after_store, pace=0.8),
        drive("gasthuissteeg-3"),
        drive(gasthuis_singel, reverse=True),
        drive("oosterstraat-4"),
        drive("oosterstraat-5", motion="slowing", part=(0.0, 0.75)),
        wait("oosterstraat-5", 0.75, 15, "queuing"),
        drive("oosterstraat-5", part=(0.75, 1.0), pace=0.6),
        drive("parkweg-2"),
    ]
    sanne = [drive("parkweg-2", reverse=True), drive("parkweg-1", reverse=True)]
    # The truck and the chilled van keep to the Ringweg, as the old town is closed to them in the morning: Kevin's
    # truck and Dewi's chilled van pass each other on its third segment at the world's shot time (07:43).
    passing = 7 * 3600 + 43 * 60
    kevin = [drive("ringweg-2"), drive("ringweg-3"), drive("ringweg-4")]
    dewi = [drive("ringweg-4", reverse=True), drive("ringweg-3", reverse=True), drive("ringweg-2", reverse=True)]

    def start_before(moves, share):
        """The start that puts a vehicle a share of the way along its second move at the passing time."""
        t = passing - moves[0]["seconds"] - round(moves[1]["seconds"] * share)
        return f"{t // 3600:02d}:{t % 3600 // 60:02d}:{t % 60:02d}"

    end = 7 * 3600 + 40 * 60 + max(sum(m["seconds"] for m in tom), 60 + sum(m["seconds"] for m in sanne))
    end_text = f"{end // 3600:02d}:{end % 3600 // 60 + 1:02d}"

    # Traffic on every road within reach of the old town, by road type, busier on the roads Tom takes. Density is
    # how full a lane is (0 to 1); the world's decorative cars, cyclists and their speeds follow it.
    AMBIENT = {"oldTown": (0.12, 1.0, 0), "cityStreet": (0.3, 0.9, 0), "mainRoad": (0.4, 0.8, 1), "motorway": (0.45, 0.9, 1)}
    BUSIER = {
        "parkweg-2": (0.5, 0.7, 1), "parkweg-1": (0.4, 0.8, 1), "oosterstraat-5": (0.6, 0.5, 2),
        "oosterstraat-4": (0.35, 0.8, 1), "oosterstraat-3": (0.35, 0.8, 1), "oosterstraat-2": (0.35, 0.9, 0),
        "buitenkade-8": (0.35, 1.0, 0), store_seg: (0.3, 1.0, 0), after_store: (0.3, 1.0, 0),
    }
    REACH = 900.0                # metres from the canal's centre

    def near(seg_id):
        return any(dist(p, (CX, CY)) < REACH for p in seg_line[seg_id])

    traffic = []
    for s in segments:
        if s["id"] not in BUSIER and not near(s["id"]):
            continue
        density, speed, congestion = BUSIER.get(s["id"], AMBIENT[s["roadType"]])
        traffic.append({"segment": s["id"], "start": "07:40", "end": end_text, "density": density, "speedFactor": speed, "congestion": congestion})
    vehicles = [
        {"id": "tom", "name": "Tom de Vries", "livery": "gemberMarketEVan", "start": "07:40", "moves": tom},
        {"id": "sanne", "name": "Sanne", "livery": "gemberMarketVan", "start": "07:41", "moves": sanne},
        {"id": "kevin", "name": "Kevin", "livery": "gemberMarketTruck", "start": start_before(kevin, 0.33), "moves": kevin},
        {"id": "dewi", "name": "Dewi", "livery": "gemberMarketChilledVan", "start": start_before(dewi, 0.62), "moves": dewi},
    ]
    lines = ["{", '  "id": "centrum-morning",', '  "map": "region",', '  "placeholder": true,', '  "loop": true,', '  "vehicles": [']
    for k, v in enumerate(vehicles):
        lines.append("    {")
        lines += [f'      "{key}": {json.dumps(v[key])},' for key in ("id", "name", "livery", "start")]
        lines.append('      "moves": [')
        lines += ["        " + json.dumps(m, separators=(", ", ": ")) + ("," if j < len(v["moves"]) - 1 else "") for j, m in enumerate(v["moves"])]
        lines += ["      ]", "    }" + ("," if k < len(vehicles) - 1 else "")]
    lines += ["  ],", '  "traffic": [']
    lines += ["    " + json.dumps(t, separators=(", ", ": ")) + ("," if j < len(traffic) - 1 else "") for j, t in enumerate(traffic)]
    lines += ["  ]", "}"]
    with open(FEED_PATH, "w", newline="\n") as f:
        f.write("\n".join(lines) + "\n")

    print(f"{len(nodes)} nodes, {len(segments)} segments, {len(areas)} areas, {len(lots)} lots; feed ends {end_text}")
    print("narrowest blocks: " + ", ".join(f"{a} to {b} {g:.0f} m" for (a, b), g in GAPS.items()))


if __name__ == "__main__":
    raise SystemExit("Run tools/maps/region.py: it draws the whole region around Centrum and writes the files.")
