"""Draws the whole region: game/content/maps/region.json and game/world/feeds/centrum-morning.json.

Centrum comes from centrum.py, unchanged; this script draws the rest around it (BUILD_BRIEF §7.2, S1):
- the town: a road loop around the moat (Noordsingel, Westersingel, Parkweg and the ring road), Noordwijk
  to the north, the Julianapark with its pond and two office blocks, and Oosterwijk to the east with
  GemberMarket Oosterwijk on a corner;
- the ring road (Ringweg) between the town and the south, which jams in the rush hours, with main roads
  crossing it;
- the south: the Gemberhaven business park with the depot, the Megamall with GemberMarket Megamall,
  big boxes;
- outside town: the motorway (Rijksweg), which curves round the south and east of the town and leaves
  the map at both ends; provincial roads at 80 km/h to Noordijk in the north and Westerbroek in the west,
  each also reached from a motorway junction, so the route through town competes with the motorway;
  back roads (Industrieweg, Vogelweg, Polderweg, Dijkweg) that experienced drivers know; the river
  Gember across the north; and GemberMarket XL off the motorway in the east.

Coordinates are metres, x east and y south. Run from the GemberMarket folder:

    python3 tools/maps/region.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import centrum as c  # noqa: E402  (draws Centrum on import)

# --- Nodes outside Centrum. Centrum's own stubs (molenstraat-west, kerkstraat-noord, parkweg-noord,
# zuiderstraat-ring, park-ring) are where the rest joins it.
NODES = {
    # the loop around the moat
    "westersingel-noord": (-40, -150),
    "westersingel-molenstraat": (-40, 350.1),
    "westersingel-ring": (-40, 703),
    "noordsingel-kerkstraat": (387.7, -150),
    "noordsingel-parkweg": (612, -150),
    # the ring road
    "westplein": (-1600, 760),
    "zuidweg-ring": (1300, 703),
    "leemstraat-ring": (1700, 703),
    "kleiweg-ring": (2200, 703),
    "oostsingel-ring": (2700, 703),
    "oostplein": (3400, 760),
    # Noordwijk and the road north
    "noordweg-vogelweg": (625, -800),
    "vogelweg-west": (-60, -820),
    "noordweg-stadsgrens": (640, -1400),
    "noordweg-polder": (760, -3600),
    # the park and Oosterwijk
    "parklaan-parkdreef": (1290, 407),
    "parklaan-steenstraat": (1290, 130),
    "parklaan-noord": (1290, -150),
    "leemstraat-noord": (1700, -150),
    "leemstraat-steenstraat": (1700, 130),
    "leemstraat-oosterweg": (1700, 407),
    "kleiweg-noord": (2200, -150),
    "kleiweg-steenstraat": (2200, 130),
    "kleiweg-oosterweg": (2200, 407),
    "oostsingel-noord": (2700, -150),
    "oostsingel-steenstraat": (2700, 130),
    "oostsingel-oosterweg": (2700, 407),
    # the south
    "zuidweg-mall": (1300, 1300),
    "zuidweg-haven": (1300, 2000),
    "depot": (800, 2000),
    "havenweg-west": (400, 2000),
    "industrieweg-bocht": (180, 1320),
    "megamall": (1800, 1300),
    "winkelboulevard-oost": (2400, 1300),
    # the east
    "xl-afslag": (4300, 790),
    "xl": (4300, 1120),
    # the motorway, its junctions and the roads from them
    "rijksweg-west": (-7600, 2700),
    "aansluiting-broek": (-5200, 2760),
    "aansluiting-hoeven": (-2600, 2840),
    "aansluiting-zuid": (1300, 2900),
    "aansluiting-oost": (5000, 700),
    "aansluiting-noord": (4300, -4300),
    "rijksweg-noord": (3500, -7200),
    "hoevenweg-westweg": (-2600, 745),
    "broekweg-westweg": (-5200, 700),
    "polderweg-west": (-1500, -3800),
    # the villages
    "noordijk-brink": (900, -6000),
    "noordijk-kerk": (880, -6400),
    "noordijk-oost": (1350, -6080),
    "noordijk-west": (400, -6120),
    "westerbroek-brink": (-6000, 650),
    "westerbroek-kerk": (-6400, 690),
}
for node_id, p in NODES.items():
    c.add_node(node_id, p)


def smooth(points, spacing=120.0):
    """A Catmull-Rom curve through the points, about `spacing` metres between samples; ends included."""
    import math
    out = [points[0]]
    for i in range(len(points) - 1):
        p0, p1, p2, p3 = points[max(0, i - 1)], points[i], points[i + 1], points[min(len(points) - 1, i + 2)]
        steps = max(1, int(math.hypot(p2[0] - p1[0], p2[1] - p1[1]) / spacing))
        for k in range(1, steps + 1):
            t = k / steps
            out.append(tuple(0.5 * (2 * p1[j] + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t
                                    + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in range(2)))
    return out


def road(prefix, name, route, road_type, first=1, curved=False, **kw):
    """A street from a route of node ids, with bend points (x, y) between them: one segment per pair of nodes.
    A curved road runs smoothly through its nodes and bends instead of in straight pieces."""
    if curved:
        # The smooth line passes exactly through every node: split it there and keep the samples between as bends.
        line = smooth([c.node_pos[item] if isinstance(item, str) else item for item in route])
        nodes = iter(item for item in route if isinstance(item, str))
        target = next(nodes)
        curved_route = []
        for p in line:
            if target is not None and c.dist(p, c.node_pos[target]) < 0.01:
                curved_route.append(target)
                target = next(nodes, None)
            else:
                curved_route.append(p)
        assert target is None, f"{prefix}: the smooth line missed node {target}"
        route = curved_route
    index, previous, bends = first, None, []
    for item in route:
        if isinstance(item, str):
            if previous is not None:
                c.add_segment(f"{prefix}-{index}", name, previous, item, road_type, bends, **kw)
                index += 1
            previous, bends = item, []
        else:
            bends.append(item)


MAIN = {"bike": True}
RING = {"lanes": 2, "speed": 70, "curve": "ring-road"}
PROVINCIAL = {"speed": 80}
MOTORWAY = {"lanes": 2}
BUSINESS = {"speed": 50}

# --- The town around the moat.
road("molenstraat", "Molenstraat", ["molenstraat-west", "westersingel-molenstraat"], "cityStreet", first=6)
road("kerkstraat", "Kerkstraat", ["kerkstraat-noord", "noordsingel-kerkstraat"], "cityStreet", first=6)
road("parkweg", "Parkweg", ["parkweg-noord", "noordsingel-parkweg"], "mainRoad", first=3, **MAIN)
road("westersingel", "Westersingel", ["westersingel-noord", (-75, 100), "westersingel-molenstraat", (-62, 540), "westersingel-ring"], "mainRoad", **MAIN)
road("noordsingel", "Noordsingel", ["westersingel-noord", (170, -172), "noordsingel-kerkstraat", (500, -158), "noordsingel-parkweg"], "mainRoad", **MAIN)
road("ringweg", "Ringweg", ["westplein", (-800, 745), "westersingel-ring", "zuiderstraat-ring", "park-ring", "zuidweg-ring",
                            "leemstraat-ring", "kleiweg-ring", "oostsingel-ring", (3050, 718), "oostplein"], "mainRoad", **RING)

# Noordwijk: Noordweg runs north out of town; Vogelweg is a residential back road from the Westersingel.
# North of the town Noordweg is a 60 km/h polder road, so the motorway round the east is a fair choice for
# Noordijk (BUILD_BRIEF §9.4: the town route wins on typical time at some hours and loses on worst case).
road("noordweg", "Noordweg", ["noordsingel-parkweg", (600, -480), "noordweg-vogelweg", (650, -1100), "noordweg-stadsgrens"], "mainRoad", **MAIN)
road("noordweg", "Noordweg", ["noordweg-stadsgrens", (700, -2500), "noordweg-polder", (850, -4800), "noordijk-brink"],
     "mainRoad", first=3, speed=60, curved=True)
road("vogelweg", "Vogelweg", ["westersingel-noord", (-90, -480), "vogelweg-west", (280, -760), "noordweg-vogelweg"], "cityStreet")

# The Julianapark between the old town and Oosterwijk: Parkdreef winds through it past the pond.
road("parkdreef", "Parkdreef", ["parkweg-oosterstraat", (820, 455), (1000, 420), (1150, 360), "parklaan-parkdreef"], "cityStreet")
road("parklaan", "Parklaan", ["zuidweg-ring", (1305, 560), "parklaan-parkdreef", "parklaan-steenstraat", (1285, -20), "parklaan-noord"], "cityStreet")
road("noorderlaan", "Noorderlaan", ["noordsingel-parkweg", (950, -165), "parklaan-noord", "leemstraat-noord", "kleiweg-noord", "oostsingel-noord"], "mainRoad", **MAIN)

# Oosterwijk: brick terraces on gently curving streets.
road("oosterweg", "Oosterweg", ["parklaan-parkdreef", (1500, 395), "leemstraat-oosterweg", (1950, 418), "kleiweg-oosterweg", (2450, 400), "oostsingel-oosterweg"], "mainRoad", **MAIN)
road("steenstraat", "Steenstraat", ["parklaan-steenstraat", (1495, 142), "leemstraat-steenstraat", (1950, 120), "kleiweg-steenstraat", (2450, 138), "oostsingel-steenstraat"], "cityStreet")
road("leemstraat", "Leemstraat", ["leemstraat-noord", (1712, -10), "leemstraat-steenstraat", (1690, 270), "leemstraat-oosterweg", (1712, 560), "leemstraat-ring"], "cityStreet")
road("kleiweg", "Kleiweg", ["kleiweg-noord", (2188, -10), "kleiweg-steenstraat", (2212, 270), "kleiweg-oosterweg", (2190, 560), "kleiweg-ring"], "cityStreet")
road("oostsingel", "Oostsingel", ["oostsingel-noord", "oostsingel-steenstraat", "oostsingel-oosterweg", "oostsingel-ring"], "mainRoad", **MAIN)

# The south: Zuidweg from the ring road to the motorway, the business park and the Megamall.
road("zuidweg", "Zuidweg", ["zuidweg-ring", (1310, 1000), "zuidweg-mall", "zuidweg-haven", (1290, 2600), "aansluiting-zuid"], "mainRoad", **MAIN)
road("havenweg", "Havenweg", ["zuidweg-haven", "depot", "havenweg-west"], "cityStreet", **BUSINESS)
road("industrieweg", "Industrieweg", ["havenweg-west", (330, 1700), "industrieweg-bocht", (40, 1000), "westersingel-ring"], "cityStreet", **BUSINESS)
road("winkelboulevard", "Winkelboulevard", ["zuidweg-mall", "megamall", "winkelboulevard-oost"], "cityStreet", **BUSINESS)

# The east: Oostweg from the ring road to the motorway, past GemberMarket XL.
road("oostweg", "Oostweg", ["oostplein", (3850, 800), "xl-afslag", (4700, 760), "aansluiting-oost"], "mainRoad", **PROVINCIAL, curved=True)
road("weidelaan", "Weidelaan", ["xl-afslag", "xl"], "cityStreet", **BUSINESS)

# The motorway, from the west edge of the map round the south and east of the town to the north edge.
road("rijksweg", "Rijksweg", ["rijksweg-west", (-6400, 2720), "aansluiting-broek", (-3900, 2810), "aansluiting-hoeven", (-600, 2900), "aansluiting-zuid",
                              (2600, 2920), (3500, 2800), (4250, 2480), (4750, 1850), (4970, 1200), "aansluiting-oost", (5050, -300), (5000, -1500),
                              (4800, -2800), "aansluiting-noord", (3950, -5300), (3700, -6300), "rijksweg-noord"],
     "motorway", **MOTORWAY, curved=True)

# Provincial roads: Westweg to Westerbroek, with Hoevenweg and Broekweg up from the motorway; Oosterdijk
# from the north junction to Noordijk.
road("westweg", "Westweg", ["westplein", (-2100, 735), "hoevenweg-westweg", (-3900, 690), "broekweg-westweg", (-5600, 690), "westerbroek-brink"], "mainRoad", **PROVINCIAL, curved=True)
road("hoevenweg", "Hoevenweg", ["aansluiting-hoeven", (-2660, 1800), "hoevenweg-westweg"], "mainRoad", speed=60, curved=True)
road("broekweg", "Broekweg", ["aansluiting-broek", (-5120, 1700), "broekweg-westweg"], "mainRoad", **PROVINCIAL, curved=True)
road("oosterdijk", "Oosterdijk", ["aansluiting-noord", (3300, -4900), (2300, -5700), "noordijk-oost"], "mainRoad", **PROVINCIAL, curved=True)

# The polder north-west: Polderweg, Dijkweg and Molenweg, back ways into Noordijk.
road("polderweg", "Polderweg", ["noordweg-polder", (-400, -3720), "polderweg-west"], "cityStreet", speed=60, curved=True)
road("dijkweg", "Dijkweg", ["polderweg-west", (-1400, -4900), (-700, -5700), "noordijk-west"], "cityStreet", speed=60, curved=True)
# Molenweg: from the west of Noordwijk over the Gember into the polder, the veteran's way round Noordweg.
road("molenweg", "Molenweg", ["vogelweg-west", (-260, -1350), (-620, -1950), (-1020, -2550), (-1320, -3200), "polderweg-west"], "cityStreet", speed=60, curved=True)

# The villages.
road("molendijk", "Molendijk", ["noordijk-west", (650, -6080), "noordijk-brink"], "cityStreet")
road("dorpsstraat", "Dorpsstraat", ["noordijk-brink", (1120, -6020), "noordijk-oost"], "cityStreet")
road("kerkweg", "Kerkweg", ["noordijk-brink", "noordijk-kerk"], "cityStreet")
road("brink", "Brink", ["westerbroek-brink", "westerbroek-kerk"], "cityStreet")


# --- Lots and sites outside Centrum: the depot, the stores and a few landmarks for the flat map.
def beside(segment_id, start, end, depth, side, setback=8.0):
    """A rectangle along a segment's straight line between its nodes, from `start` to `end` metres from
    its first node, `setback` metres off the centre line and `depth` deep; side +1 is to the right of
    the direction of travel (x east, y south), -1 to the left."""
    s = next(seg for seg in c.segments if seg["id"] == segment_id)
    (x0, y0), (x1, y1) = c.node_pos[s["from"]], c.node_pos[s["to"]]
    length = c.dist((x0, y0), (x1, y1))
    ux, uy = (x1 - x0) / length, (y1 - y0) / length
    nx, ny = -uy * side, ux * side

    def at(a, off):
        return [round(x0 + ux * a + nx * off, 1), round(y0 + uy * a + ny * off, 1)]
    return [at(start, setback), at(end, setback), at(end, setback + depth), at(start, setback + depth)]


def lot(lot_id, kind, segment_id, start, end, depth, side, site=""):
    entry = {"id": lot_id, "kind": kind, "faces": segment_id}
    if site:
        entry["site"] = site
    entry["polygon"] = beside(segment_id, start, end, depth, side)
    c.lots.append(entry)


def site(site_id, kind, name, node_id, segment_id, start, end, depth, side):
    """A store or the depot: its lot beside the segment that ends at its stop node."""
    lot(site_id, kind, segment_id, start, end, depth, side, site=site_id)
    c.sites.append({"id": site_id, "kind": kind, "name": name, "node": node_id, "lot": site_id})


site("depot", "depot", "GemberMarket depot", "depot", "havenweg-1", 120, 420, 160, +1)
site("oosterwijk", "store", "GemberMarket Oosterwijk", "leemstraat-oosterweg", "oosterweg-1", 340, 410, 45, -1)
site("megamall", "store", "GemberMarket Megamall", "megamall", "winkelboulevard-1", 300, 490, 80, -1)
site("xl", "store", "GemberMarket XL", "xl", "weidelaan-1", 140, 320, 120, -1)
site("noordijk", "store", "GemberMarket Noordijk", "noordijk-kerk", "kerkweg-1", 250, 390, 40, +1)
site("westerbroek", "store", "GemberMarket Westerbroek", "westerbroek-kerk", "brink-1", 250, 390, 40, -1)
lot("kantoren-parklaan-1", "office", "parklaan-1", 120, 190, 60, +1)
lot("kantoren-parklaan-2", "office", "parklaan-1", 210, 280, 60, +1)
lot("megamall-hal", "bigBox", "winkelboulevard-2", 20, 560, 300, -1)
lot("bouwmarkt", "bigBox", "winkelboulevard-1", 60, 380, 160, +1)
lot("meubelhal", "bigBox", "winkelboulevard-2", 80, 480, 160, +1)


# --- Areas: neighbourhoods, the park and its pond, the business parks, the villages.
def ellipse(cx, cy, rx, ry, wobble=0.0, n=36):
    import math
    return [[round(cx + rx * (1 + wobble * math.sin(3 * k * 2 * math.pi / n)) * math.cos(k * 2 * math.pi / n), 1),
             round(cy + ry * (1 + wobble * math.sin(3 * k * 2 * math.pi / n)) * math.sin(k * 2 * math.pi / n), 1)] for k in range(n)]


def area(area_id, kind, name, polygon):
    c.areas.append({"id": area_id, "kind": kind, "name": name, "polygon": [[round(x, 1), round(y, 1)] for x, y in polygon]})


area("noordwijk", "suburb", "Noordwijk", [(-250, -1450), (1250, -1450), (1250, -190), (-250, -190)])
area("westwijk", "suburb", "Westwijk", [(-1500, -100), (-100, -100), (-100, 690), (-1500, 720)])
area("julianapark", "park", "Julianapark", [(660, -120), (1260, -120), (1260, 680), (660, 680)])
area("vijver", "water", "Vijver", ellipse(960, 220, 150, 85, wobble=0.08))
area("oosterwijk", "suburb", "Oosterwijk", [(1320, -120), (2680, -120), (2680, 680), (1320, 680)])
area("gemberhaven", "businessPark", "Gemberhaven", [(80, 1050), (1260, 1050), (1260, 2400), (300, 2400), (80, 1500)])
area("megamall", "businessPark", "Megamall", [(1340, 800), (2450, 800), (2450, 1700), (1340, 1700)])
area("weidepark", "businessPark", "Weidepark", [(4100, 840), (4600, 840), (4600, 1300), (4100, 1300)])
area("noordijk", "village", "Noordijk", ellipse(850, -6200, 650, 380, wobble=0.1))
area("westerbroek", "village", "Westerbroek", ellipse(-6200, 680, 420, 330, wobble=0.1))


def river(area_id, name, line, half_width):
    """A river as a water area: the line offset to both sides."""
    import math
    left, right = [], []
    for i, (x, y) in enumerate(line):
        (ax, ay), (bx, by) = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
        length = math.hypot(bx - ax, by - ay)
        nx, ny = -(by - ay) / length, (bx - ax) / length
        left.append((x + nx * half_width, y + ny * half_width))
        right.append((x - nx * half_width, y - ny * half_width))
    area(area_id, "water", name, [(round(x), round(y)) for x, y in left + right[::-1]])


# The Gember meanders west across the north of the region, under Noordweg and the motorway.
GEMBER = [(5600, -2900), (5000, -2600), (4300, -2450), (3500, -2650), (2700, -2500), (2000, -2150), (1300, -2250), (650, -2050),
          (0, -2250), (-700, -2600), (-1500, -2450), (-2300, -2150), (-3200, -2300), (-4100, -2700), (-5000, -2550), (-6000, -2250), (-7000, -2400)]
river("gember", "Gember", smooth(GEMBER, 150), 22)

c.write_files()
