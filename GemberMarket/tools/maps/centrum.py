"""Draws the town of the region: Centrum with its old town, and the neighbourhoods round it.

A medium-sized Dutch town as such towns grew, not as a compass draws them, and not a small copy of the demo's city
(the designer's answers to Q21, Q63 and Q67):
- the Gember, a stream from the northern polder, bends through the old town between two quays, the Binnenkade and the
  Buitenkade, and ends in a harbour south of the ring road;
- the old town is small and lies on both banks, with a crooked market on the west bank and lanes cut through its blocks;
- on the west side a canal with straight edges and a few corners, the Singelgracht, runs round it between two quays,
  with a bit of green at the one gate that is left; on the east side the town has grown straight past the old wall (the
  Walstraat);
- outside it a handful of neighbourhoods of houses with gardens, each with streets of its own direction. They end where
  they end: past the Westersingel in the west, over the Noordsingel in the north, and in the north-east and south-west
  there are fields right up to the main roads and the canal.

Water and the old streets are drawn by hand below; draw.py cuts up the blocks between them. `region.py` calls this
module, draws the rest of the region round it and writes both JSON files. They are generated: change the scripts and
run region.py again from the GemberMarket folder, then check the map with
`dotnet run --project src/GemberMarket.Cli -- map-svg region`:

    python3 tools/maps/region.py

Coordinates are metres, x east and y south (BUILD_BRIEF §5.8).
"""
import heapq
import json
import math
import os

import draw as c
from draw import Cutter, Plan, Water, beside, curve, eased, faces, inset, middle_of, size_of

MAP_PATH = os.path.join(c.ROOT, "game", "content", "maps", "region.json")
FEED_PATH = os.path.join(c.ROOT, "game", "world", "feeds", "centrum-morning.json")
OLD_TOWN_ACCESS = {"maxSize": "s", "zeroEmissionOnly": True, "hours": ["07:00-11:00"]}
RESIDENTIAL = 30                 # km/h in the neighbourhoods' own streets, so nobody takes them as a shortcut

# --- Where the rest of the region joins the town (region.py names these nodes).
WEST_NORTH, WEST_MILL, WEST_RING = (-40, -150), (-64, 326), (-40, 703)
NORTH_CHURCH, NORTH_PARK = (196, -178), (612, -150)
PARK_EAST, PARK_RING, SOUTH_RING = (612, 407), (612, 703), (248, 703)

# --- Water: one stream, and one canal dug with a ruler round the west side of the old town. The city has the bending
# canals, the wide river and the star-shaped moat.
STREAM_HALF = 8.5                # a stream, not a canal: 17 m of water
QUAY = STREAM_HALF + c.STREET_HALF
GEMBER = curve([(310, -2140), (240, -1700), (330, -1250), (250, -800), (300, -480), (262, -270), (302, -130), (288, -20), (300, 87), (317, 152),
                (360, 206), (375, 267), (349, 324), (336, 376), (360, 428), (398, 472), (393, 527), (370, 600), (346, 690), (352, 770), (398, 900), (470, 1060), (505, 1250)])
CANAL = [(299, 79), (170, 84), (126, 300), (160, 462), (214, 536), (389, 546)]
CANAL_HALF = 10.0
CANAL_QUAY = CANAL_HALF + c.STREET_HALF
HARBOUR = [(430, 1290), (760, 1270)]

# --- The old town's streets.
MARKT = [(222, 286), (257, 268), (281, 260), (307, 286), (301, 316), (254, 338), (234, 322)]
# Along the inner side of the canal, but for the small green in front of the Molenpoort.
SINGEL = eased([(316, 101), (288, 99), (184, 100), (165, 190), (181, 230), (181, 286), (149, 332), (176, 455), (222, 520), (366, 526), (410, 513)], 10)
WALSTRAAT = eased([(410, 513), (435, 504), (452, 464), (487, 428), (500, 389), (480, 334), (490, 303), (517, 264), (504, 219), (467, 195), (418, 146), (401, 114),
                   (352, 113), (316, 101)], 16)
WHOLE = [(246, 236), (285, 352)]  # in the blocks of the Grote Kerk and the town hall, which no lane cuts through
STORE_AT = 431                   # how far south on the Buitenkade the store stands
STORE_WIDTH, STORE_DEPTH = 34.0, 22.0

NEIGHBOURHOODS = [
    # (id, name, a point in it, the direction of its streets, how far apart they are, how long its blocks are, style)
    ("singelkwartier", "Singelkwartier", (0, 100), 96, 70, 100, "villas"),
    ("emmakwartier", "Emmakwartier", (150, -60), -24, 70, 130, "villas"),
    ("molenbuurt", "Molenbuurt", (20, 380), 4, 66, 90, "low"),
    ("vogelbuurt", "Vogelbuurt", (-150, 120), 14, 68, 120, "low"),
    ("noordsingelbuurt", "Noordsingelbuurt", (90, -260), -8, 68, 110, "low"),
    ("beekkwartier", "Beekkwartier", (430, -60), 14, 76, 110, "villas"),
    ("parkbuurt", "Parkbuurt", (600, 200), 76, 66, 84, "tall"),
    ("havenbuurt", "Havenbuurt", (540, 500), 58, 66, 90, "low"),
    ("weegbrug", "Weegbrug", (540, 820), 4, 74, 84, "offices"),
]
STREETS = ["Prins Hendriklaan", "Regentesselaan", "Molenwal", "Merelstraat", "Tulpstraat", "Beeklaan", "Lindestraat", "Ankerstraat", "Weegbrugweg"]
LANES = ["Korte Steeg", "Bakkerssteeg", "Wolstraat", "Weverssteeg", "Papensteeg", "Lange Steeg", "Torensteeg", "Kuiperssteeg"]
SHOPS = ("markt", "kerkstraat", "molenstraat", "zuiderstraat", "oosterstraat", "brugstraat", "vismarkt")
ROWS = {
    "old": ("canalHouse", 6, 13, {"shortest": 6}),
    "tall": ("terrace", 7, 11, {"shortest": 8, "longest": 44, "gap": 4}),
    "low": ("terrace", 11, 10, {"shortest": 10, "longest": 28, "gap": 8}),
    "villas": ("terrace", 14, 10, {"shortest": 10, "longest": 17, "gap": 10}),
    "offices": ("office", 16, 18, {"shortest": 20, "longest": 32, "gap": 20}),
}
# Where the main roads have houses along them outside the neighbourhoods: (x, y, radius).
RIBBONS = {
    "noordsingel": [(440, -170, 110)],
    "westersingel": [(-80, 650, 60)],
    "parkweg": [(640, 640, 50)],
    "zuiderstraat": [(248, 672, 30)],
}
SPECIAL = [
    # (lot, kind, a point it stands at, setback, depth, width, site)
    ("grote-kerk", "canalHouse", (262, 264), 6, 51, 29, ""),
    ("stadhuis", "shopWithHomes", (283, 342), 6, 20, 34, ""),
]


def nearest(line, p):
    """The point of a line nearest to another point."""
    run = c.length_until(line, p)
    for a, b in zip(line, line[1:]):
        if run <= c.dist(a, b):
            break
        run -= c.dist(a, b)
    return tuple(c.rounded(c.along((a, b), run / c.dist(a, b))))


def in_town(line, north, south):
    """The part of a line from the stream's first point past `north` to its last before `south` (y)."""
    return [p for p in line if north < p[1] < south]


def draw():
    """Draws the town into draw.py's lists of nodes, segments, areas, lots and sites."""
    stream = Water("gembergracht", "Gembergracht", GEMBER, STREAM_HALF)
    canal = Water("singelgracht", "Singelgracht", CANAL, CANAL_HALF)
    harbour = Water("gemberhaven-water", "Haven", HARBOUR, 45)

    plan = Plan()
    outer_quay, inner_quay = beside(in_town(GEMBER, 84, 524), -QUAY), beside(in_town(GEMBER, 84, 524), QUAY)[::-1]
    plan.add("buitenkade", "Buitenkade", "oldTown", outer_quay, trim=True)
    plan.add("binnenkade", "Binnenkade", "oldTown", inner_quay, trim=True)
    plan.add("singel", "Singel", "oldTown", SINGEL)
    plan.add("walstraat", "Walstraat", "oldTown", WALSTRAAT)
    plan.add("markt", "Grote Markt", "oldTown", MARKT + MARKT[:1])

    # The old roads out of town, crooked inside it. Outside the canal they are ordinary streets.
    outer = beside(CANAL, CANAL_QUAY)
    north, west, south = nearest(outer, (246, 65)), nearest(outer, (118, 262)), nearest(outer, (262, 556))
    plan.add("kerkstraat", "Kerkstraat", "oldTown", eased([(281, 260), (265, 195), (248, 167), (255, 123), (249, 100), north]))
    plan.add("kerkstraat-buiten", "Kerkstraat", "cityStreet", eased([north, (232, -20), (204, -100), NORTH_CHURCH]))
    plan.add("molenstraat", "Molenstraat", "oldTown", eased([(222, 286), (196, 278), (152, 264), west]))
    plan.add("molenstraat-buiten", "Molenstraat", "cityStreet", eased([west, (60, 264), (0, 290), WEST_MILL]))
    plan.add("zuiderstraat", "Zuiderstraat", "oldTown", eased([(254, 338), (261, 389), (246, 441), (264, 521), south]))
    plan.add("zuiderstraat-buiten", "Zuiderstraat", "cityStreet", [south, (258, 630), SOUTH_RING])
    plan.add("oosterstraat", "Oosterstraat", "oldTown", eased([(307, 286), (336, 294), (369, 297), (403, 316), (447, 334), (487, 353)]))
    plan.add("oosterstraat-buiten", "Oosterstraat", "cityStreet", [(487, 353), (540, 382), PARK_EAST])
    plan.add("brugstraat", "Brugstraat", "oldTown", eased([(271.4, 221), (316, 222), (362, 211), (398, 199), (425, 178), (442, 170)]))
    plan.add("noorderstraat", "Noorderstraat", "cityStreet", curve([(442, 170), (500, 90), (536, -30), (530, -166)]), trim=True)
    plan.add("vismarkt", "Vismarkt", "oldTown", eased([(261, 389), (298, 399), (337, 389), (373, 382), (409, 398), (451, 412), (494, 426)]), trim=True)
    plan.add("kerksteeg", "Kerksteeg", "oldTown", eased([(178, 197), (215, 191), (256, 180)]), trim=True)
    plan.add("gasthuisstraat", "Gasthuisstraat", "oldTown", eased([(246, 441), (301, 454), (358, 446)]), trim=True)

    # The roads round the town, and the edges of the neighbourhoods.
    plan.add("westersingel", "Westersingel", "mainRoad", curve([WEST_NORTH, (-72, -50), (-84, 70), (-58, 200), WEST_MILL, (-92, 460), (-76, 600), WEST_RING], 40))
    plan.add("noordsingel", "Noordsingel", "mainRoad", curve([WEST_NORTH, (76, -194), NORTH_CHURCH, (330, -160), (470, -180), NORTH_PARK], 40))
    plan.add("parkweg", "Parkweg", "mainRoad", curve([NORTH_PARK, (648, 0), (680, 140), (664, 280), PARK_EAST, (640, 500), (656, 600), PARK_RING], 40))
    for key, name, line in [
        ("buitensingel", "Buitensingel", [north] + outer[1:-1] + [south]),
        ("molenwal", "Molenwal", [(142, 456), (60, 442), (-20, 456), (-92, 448)]),
        ("beekkade", "Beekkade", beside(in_town(GEMBER, -172, 112), -22)),
        ("emmalaan", "Emmalaan", curve([outer[1], (112, 10), (84, -70), (12, -168)], 20)),
        ("kastanjelaan", "Kastanjelaan", [(490, 108), (570, 88), (684, 112)]),
        ("havenstraat", "Havenstraat", [(442, 488), (500, 566), (570, 604), (664, 590)]),
        ("vinkenlaan", "Vinkenlaan", curve([(-78, 0), (-156, -34), (-234, 20), (-226, 120), (-274, 196), (-212, 270), (-62, 296)], 24)),
        ("tuinstraat", "Tuinstraat", curve([(222, -176), (232, -280), (150, -372), (48, -336), (-24, -262), (-4, -162)], 24)),
    ]:
        plan.add(key, name, "cityStreet", line, trim=True)
    plan.add("weegbrug", "Weegbrug", "cityStreet", [PARK_RING, (620, 768), (606, 884), (478, 872), (454, 776), (620, 768)])

    stop = min(outer_quay, key=lambda p: abs(p[1] - STORE_AT))
    neighbourhoods = cut_up(plan)
    residential = {key: {"speed": RESIDENTIAL} for key in ("buitensingel", "molenwal", "beekkade", "emmalaan", "kastanjelaan", "havenstraat", "vinkenlaan", "tuinstraat", "weegbrug")}
    residential.update({line[0]: {"speed": RESIDENTIAL} for line in plan.lines if line[0].startswith("straat-")})
    c.add_streets(plan, one_way=("buitenkade", "binnenkade"), access=OLD_TOWN_ACCESS, options=residential, named=[
        ("westersingel-noord", WEST_NORTH), ("westersingel-molenstraat", WEST_MILL), ("westersingel-ring", WEST_RING), ("noordsingel-kerkstraat", NORTH_CHURCH),
        ("noordsingel-parkweg", NORTH_PARK), ("parkweg-oosterstraat", PARK_EAST), ("park-ring", PARK_RING), ("zuiderstraat-ring", SOUTH_RING), ("centrum-stop", stop)])

    canal.runs_into(stream, False, loops=True)
    canal.runs_into(stream, True, loops=True)
    stream.runs_into(harbour, True)
    ground(neighbourhoods, (canal, stream, harbour))

    # The store stands on the Buitenkade with its stop in front of the door.
    side, before = -1, c.length_until(outer_quay, stop)
    store = {"id": "centrum", "kind": "store", "faces": next(s["id"] for s in c.segments if s["to"] == "centrum-stop"), "site": "centrum",
             "polygon": c.place(outer_quay, side, 6, STORE_DEPTH, before, STORE_WIDTH)}
    c.sites.append({"id": "centrum", "kind": "store", "name": "GemberMarket Centrum", "node": "centrum-stop", "lot": "centrum"})
    c.add_rows(neighbourhoods, ROWS, SHOPS, RIBBONS, SPECIAL, first=[store], quays="kade")


def cut_up(plan):
    """Cuts every neighbourhood into blocks; gives (id, outline, style) for each, the old town's blocks last."""
    points, joins = plan.build()
    blocks = faces(points, joins)
    cutter = Cutter(plan, 3)
    cutter.ends = [points[v] for v in joins if len(joins[v]) > 2]
    done = []
    for (name, _, seed, angle, width, length, style), street in zip(NEIGHBOURHOODS, STREETS):
        block = next((b for b in blocks if c.inside(b, seed)), None)
        assert block is not None, f"no streets all round {name}"
        assert size_of(block) < 200000, f"{name} isn't closed in"
        blocks.remove(block)
        cutter.grid(block, angle, width, length, street, bend=0 if style in ("tall", "offices") else 14)
        done.append((name, block, style))
    outline = SINGEL + WALSTRAAT[1:-1]
    wet = GEMBER + [c.along(leg, k / 12) for leg in zip(CANAL, CANAL[1:]) for k in range(12)]
    for block in sorted((b for b in blocks if c.inside(outline, middle_of(b)) and size_of(b) > 900), key=lambda b: (round(middle_of(b)[0]), round(middle_of(b)[1]))):
        if c.inside(block, middle_of(MARKT)):
            done.append(("grote-markt", block, "square"))
        elif any(c.inside(block, p) for p in WHOLE):
            done.append(("oud", block, "old"))
        elif not any(c.inside(block, p) for p in wet):         # not the ground between two quays, which is the water itself
            done += [("oud", piece, "old") for piece in cutter.crooked(block, 7000, LANES[len(done) % len(LANES)])]
    return done


def ground(neighbourhoods, waters):
    """The areas: the old town, the market, the neighbourhoods and the water."""
    def add(area_id, kind, name, polygon):
        c.areas.append({"id": area_id, "kind": kind, "name": name, "polygon": [c.rounded(p) for p in polygon]})

    # Both halves of the old town's outline run anticlockwise on the map, so outside is on their right.
    add("centrum", "oldTown", "Centrum", beside(SINGEL, 7)[:-1] + beside(WALSTRAAT, 7)[:-1])
    names = {n[0]: n[1] for n in NEIGHBOURHOODS}
    for name, block, style in neighbourhoods:
        if style == "square":
            add(name, "square", "Grote Markt", inset(block, 6))
        elif style != "old":
            add(name, "businessPark" if style == "offices" else "suburb", names[name], block)
    for water in waters:
        c.areas.append({"id": water.id, "kind": "water", "name": water.name, "polygon": [list(p) for p in water.polygon()]})


# --- The scripted feed: Tom's e-van delivers to Centrum along the stream; Sanne drives up Parkweg.
SPEED = {"oldTown": 5.5, "cityStreet": 8.0, "mainRoad": 11.0}    # m/s, a little under the road types' maximum speeds


def way(start, end, streets):
    """The quickest way between two nodes along some streets, by name: (segment, whether it is driven backwards)."""
    near = {}
    for s in c.segments:
        if s["name"] in streets:
            seconds = c.length_of(c.seg_line[s["id"]]) / SPEED[s["roadType"]]
            near.setdefault(s["from"], []).append((seconds, s["to"], s, False))
            if not s.get("oneWay"):
                near.setdefault(s["to"], []).append((seconds, s["from"], s, True))
    queue, seen, count = [(0.0, 0, start, [])], set(), 0
    while queue:
        spent, _, node, route = heapq.heappop(queue)
        if node == end:
            return route
        if node not in seen:
            seen.add(node)
            for seconds, other, s, back in near.get(node, ()):
                count += 1
                heapq.heappush(queue, (spent + seconds, count, other, route + [(s, back)]))
    raise AssertionError(f"no way from {start} to {end}")


def write_feed():
    def drive(leg, motion="driving", part=(0.0, 1.0)):
        s, back = leg
        a, b = part
        frm, to = (1 - a, 1 - b) if back else (a, b)
        seconds = max(1, math.ceil(c.length_of(c.seg_line[s["id"]]) * (b - a) / SPEED[s["roadType"]]))
        return {"segment": s["id"], "from": round(frm, 3), "to": round(to, 3), "seconds": seconds, "motion": motion}

    def wait(leg, at, seconds, motion, doors=False):
        at = round(1 - at if leg[1] else at, 3)
        move = {"segment": leg[0]["id"], "from": at, "to": at, "seconds": seconds, "motion": motion}
        if doors:
            move["doorsOpen"] = True
        return move

    streets = ("Parkweg", "Oosterstraat", "Walstraat", "Buitenkade")
    there, back = way("park-ring", "centrum-stop", streets), way("centrum-stop", "park-ring", streets)
    out = next(i for i, leg in enumerate(back) if "parkweg-oosterstraat" in (leg[0]["from"], leg[0]["to"]))       # where he queues for Parkweg
    tom = [drive(leg) for leg in there[:-1]]
    tom += [drive(there[-1], part=(0.0, 0.8)), drive(there[-1], "slowing", (0.8, 1.0)), wait(there[-1], 1, 8, "stopped"),
            wait(there[-1], 1, 240, "unloading", doors=True), wait(there[-1], 1, 6, "stopped")]
    tom += [drive(leg) for leg in back[:out]]
    tom += [drive(back[out], "slowing", (0.0, 0.6)), wait(back[out], 0.6, 15, "queuing"), drive(back[out], part=(0.6, 1.0))]
    tom += [drive(leg) for leg in back[out + 1:]]
    up = way("park-ring", "noordsingel-parkweg", ("Parkweg",))
    sanne = [drive(leg) for leg in up]
    end = 7 * 3600 + 40 * 60 + max(sum(m["seconds"] for m in tom), 60 + sum(m["seconds"] for m in sanne))
    end_text = f"{end // 3600:02d}:{end % 3600 // 60 + 1:02d}"

    def busy(leg, density, speed, congestion):
        return {"segment": leg[0]["id"], "start": "07:40", "end": end_text, "density": density, "speedFactor": speed, "congestion": congestion}

    traffic = [busy(leg, 0.45, 0.75, 1) for leg in up]
    traffic += [busy(back[out], 0.6, 0.5, 2), busy(there[-1], 0.15, 1, 0), busy(back[0], 0.15, 1, 0)]
    vehicles = [
        {"id": "tom", "name": "Tom de Vries", "livery": "gemberMarketEVan", "start": "07:40", "moves": tom},
        {"id": "sanne", "name": "Sanne", "livery": "gemberMarketVan", "start": "07:41", "moves": sanne},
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
    with open(FEED_PATH, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    return end_text


def write_files():
    """Writes region.json with everything drawn so far, then the centrum-morning feed."""
    c.dump(MAP_PATH, [("id", "region"), ("name", "GemberMarket region"), ("placeholder", True)],
           [("nodes", c.nodes), ("segments", c.segments), ("areas", c.areas), ("lots", c.lots), ("sites", c.sites)])
    end = write_feed()
    print(f"region: {len(c.nodes)} nodes, {len(c.segments)} segments, {len(c.areas)} areas, {len(c.lots)} lots; feed ends {end}")


if __name__ == "__main__":
    raise SystemExit("Run tools/maps/region.py: it draws the whole region around the town and writes the files.")
