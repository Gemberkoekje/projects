"""Draws the 3D world's large size, the city of Lindervoort: game/world/maps/city.json.

A city isn't drawn with a compass, so neither is this one. It is put together the way Dutch cities grew:
- a river that bends, with the oldest streets along it and along a stream that became the Oude Gracht;
- a crooked old town round them, with two later canals and a moat that still has its bastions, except in the east,
  where it was filled in and a dock was dug;
- the old roads out of town, and between them one neighbourhood after another, each with streets of its own
  direction: tall terraces near the moat, low ones and blocks of flats farther out, some offices along the ring road;
- a smaller side across the river, two parks, and an edge that lies farther out in one place than in another.

Rivers, canals and the old roads are drawn by hand below. The blocks between them are cut up by the script, with a
fixed seed, so the same script always draws the same city. It is only for looking at: no scenario uses it. Run it
through sizes.py, from the GemberMarket folder:

    python3 tools/maps/sizes.py

Coordinates are metres, x east and y south, drawn with the tools in draw.py.
"""
import math

import draw as c
from draw import Cutter, Plan, Water, along, beside, curve, eased, faces, inset, middle_of, size_of

FAR = 3000
CANAL = c.CANAL_HALF
MOAT = c.MOAT_HALF


# --- The river and the canals.
RIVER = curve([(-FAR, -760), (-2200, -640), (-1500, -330), (-1000, -190), (-640, -215), (-300, -205), (-40, -240), (220, -300), (520, -315),
               (840, -190), (1180, 40), (1650, 130), (2300, -40), (FAR, -260)], 30)


def river_half(x):
    return 50 + 7 * math.sin(x / 310 + 0.6) + 4 * math.sin(x / 120)


OUDE_GRACHT = [(-52, -245), (-58, -150), (-30, -80), (-24, -10), (-36, 60), (4, 130), (8, 200), (-42, 275), (-62, 365)]
NIEUWE_GRACHT = [(8, 172), (75, 176), (150, 158), (212, 96), (236, 10), (226, -80), (196, -160), (206, -300)]
KROMME_GRACHT = [(-30, 252), (-105, 238), (-176, 176), (-222, 92), (-214, -10), (-236, -90), (-222, -215)]
SINGELGRACHT = [(-452, -225), (-442, -110), (-456, -28), (-532, 14), (-462, 72), (-424, 150), (-388, 182), (-436, 262), (-338, 254), (-262, 306),
                (-226, 330), (-196, 410), (-134, 348), (-20, 366), (24, 372), (78, 444), (112, 362), (206, 346), (258, 330), (342, 392), (338, 292), (372, 206), (392, 128)]
DOCK = [(545, -330), (520, -190), (498, -92)]


def draw():
    """Draws the whole city into draw.py's lists of nodes, segments, areas, lots and sites."""
    river = Water("gember", "Gember", RIVER, river_half)
    moat = Water("singelgracht", "Singelgracht", eased(SINGELGRACHT, 13), MOAT)
    oude = Water("oude-gracht", "Oude Gracht", curve(OUDE_GRACHT), CANAL)
    nieuwe = Water("nieuwe-gracht", "Nieuwe Gracht", curve(NIEUWE_GRACHT), CANAL)
    kromme = Water("kromme-gracht", "Kromme Gracht", curve(KROMME_GRACHT), CANAL)
    dock = Water("oosterdok", "Oosterdok", DOCK, 46)

    plan = Plan()
    quays(plan, oude, "Oude Gracht")
    quays(plan, nieuwe, "Nieuwe Gracht")
    quays(plan, kromme, "Kromme Gracht")

    # Along the river: the kade, round the dock, and the other bank.
    south = beside(RIVER, lambda x: river_half(x) + 10)
    west_kade = [p for p in south if -870 < p[0] < 455]
    dock_quay = eased([beside(DOCK, 56)[0], beside(DOCK, 56)[1], along(beside(DOCK, 56)[1:], 1.12), along(beside(DOCK, -56)[1:], 1.12), beside(DOCK, -56)[1], beside(DOCK, -56)[0]], 6)
    plan.add("kade", "Prins Hendrikkade", "cityStreet", west_kade + [(500, south_at(south, 500))], trim=True)
    plan.add("dok", "Dokkade", "cityStreet", dock_quay, trim=True)
    plan.add("oosterkade", "Oosterkade", "cityStreet", [(560, south_at(south, 560))] + [p for p in south if 575 < p[0] < 905], trim=True)
    north = beside(RIVER, lambda x: -river_half(x) - 10)
    plan.add("noorderkade", "Noorderkade", "cityStreet", [p for p in north if -860 < p[0] < 400], trim=True)

    # The old roads, crooked in the old town and wider outside it.
    plan.add("breestraat", "Breestraat", "oldTown", eased([(-505, -76), (-385, -66), (-305, -40), (-250, -46), (-190, -40), (-130, -18), (-70, -24), (12, -20), (76, -44), (140, -30), (200, -34), (264, -36), (330, -14), (412, -20)]))
    plan.add("nieuwstraat", "Nieuwstraat", "oldTown", eased([(118, -240), (98, -170), (92, -110), (76, -44), (92, 30), (84, 96), (100, 140), (106, 206), (140, 270), (160, 322), (170, 388), (184, 462)]))
    plan.add("dam-noord", "Dam", "oldTown", [(-30, -104), (92, -112)], trim=True)
    plan.add("haarlemmerstraat", "Haarlemmerstraat", "oldTown", eased([(-404, 72), (-330, 58), (-250, 40), (-180, 44), (-110, 66), (-60, 58), (10, 48), (92, 30)]))
    plan.add("kerkstraat", "Kerkstraat", "oldTown", eased([(92, 30), (150, 46), (214, 34), (262, 44), (330, 62), (408, 50)]))
    plan.add("overtoom-oud", "Leidsestraat", "oldTown", eased([(-122, 62), (-146, 128), (-160, 178), (-196, 222), (-236, 262), (-272, 300), (-300, 352), (-326, 402)]), trim=True)
    plan.add("singel", "Singel", "oldTown", curve([(-405, -190), (-408, -70), (-404, 72), (-376, 142), (-318, 214), (-236, 262), (-130, 306), (-20, 326), (70, 330), (150, 312), (240, 292), (302, 240), (340, 178), (408, 50)]), trim=True)
    plan.add("plantsoen", "Plantsoen", "cityStreet", curve([(408, 50), (412, -20), (404, -120), (396, -260)]), trim=True)
    plan.add("stadhouderskade", "Stadhouderskade", "cityStreet", curve([(-508, -170), (-505, -76), (-574, 6), (-560, 92), (-486, 172), (-474, 290), (-326, 402), (-196, 458), (-60, 418), (72, 488), (184, 462), (330, 440), (398, 372), (408, 262), (452, 140), (408, 50)]), trim=True)

    # The roads out of town.
    plan.add("westerweg", "Westerweg", "mainRoad", curve([(-505, -76), (-640, -88), (-800, -40), (-1010, 20), (-1400, 30), (-1800, 170), (-2400, 230)], 30))
    plan.add("overtoom", "Overtoom", "mainRoad", curve([(-326, 402), (-410, 520), (-560, 640), (-720, 800), (-980, 960), (-1500, 1300), (-2300, 1700)], 30))
    plan.add("zuiderweg", "Zuiderweg", "mainRoad", curve([(184, 462), (214, 600), (196, 760), (250, 960), (180, 1400), (330, 2300)], 30))
    plan.add("oosterweg", "Oosterweg", "mainRoad", curve([(412, -20), (560, 26), (700, 96), (880, 230), (1090, 330), (1500, 380), (2300, 640)], 30))
    plan.add("grote-brug", "Grote Brug", "mainRoad", [(118, -240), (104, -372)])
    plan.add("noordweg", "Noordweg", "mainRoad", curve([(104, -372), (96, -470), (30, -600), (60, -800), (190, -1200), (40, -2400)], 30))
    # A ring road that was never finished: across the river in the west, and no farther round than the Zuiderweg.
    plan.add("ringbaan", "Ringbaan", "mainRoad", curve([(-1250, -1900), (-1010, -900), (-880, -480), (-826, -300)], 30) + [(-838, -130), (-806, -38)])
    plan.add("ringbaan-zuid", "Ringbaan", "mainRoad", curve([(-806, -38), (-790, 120), (-782, 290), (-706, 430), (-560, 625), (-430, 748), (-250, 772), (-60, 726), (90, 716), (200, 728)], 30), trim=True)

    # The edges of the neighbourhoods. The city stops short of its ring road in the west and the south-west and has
    # grown past it elsewhere; towards the south-east there are still fields.
    for key, name, line in [
        ("houtmankade", "Houtmankade", [(-664, -160), (-690, -76)]),
        ("admiraalstraat", "Admiraalstraat", [(-648, -84), (-655, -20), (-640, 130), (-668, 250), (-626, 348), (-520, 470), (-440, 545)]),
        ("clercqstraat", "De Clercqstraat", [(-474, 290), (-626, 348)]),
        ("baarsjesweg", "Baarsjesweg", [(-668, 250), (-782, 214)]),
        ("vondelkade", "Vondelkade", curve([(-196, 458), (-236, 560), (-322, 650), (-385, 746)], 20)),
        ("ruysdaelstraat", "Ruysdaelstraat", [(-262, 596), (-90, 622), (40, 600), (212, 622)]),
        ("ceintuurbaan", "Ceintuurbaan", [(210, 640), (330, 694), (466, 640), (548, 556)]),
        ("linnaeusstraat", "Linnaeusstraat", curve([(398, 372), (470, 450), (560, 566)], 20)),
        ("dapperstraat", "Dapperstraat", [(446, 150), (560, 190), (690, 300), (800, 392), (900, 246)]),
        ("oosterparkstraat", "Oosterparkstraat", [(560, 190), (548, 330), (474, 454)]),
        ("molukkenstraat", "Molukkenstraat", [(560, 566), (668, 520), (690, 430), (640, 258)]),
        ("czaar-peterstraat", "Czaar Peterstraat", [(576, 32), (640, -20), (690, -120), (716, -215)]),
        ("cruquiusweg", "Cruquiusweg", [(726, 112), (768, 34), (850, 6), (842, -96), (690, -120)]),
        ("middenweg", "Middenweg", [(900, 244), (944, 150), (1040, 176), (1060, 236), (1152, 250), (1146, 340)]),
        ("tuinlaan", "Tuinlaan", [(-706, 430), (-792, 470), (-822, 590), (-912, 652), (-842, 752), (-692, 776)]),
        ("westlaan", "Westlaan", [(-782, 262), (-878, 240), (-938, 306), (-1014, 214), (-968, 112), (-990, 14)]),
        ("zuidlaan", "Zuidlaan", [(-250, 772), (-262, 882), (-136, 900), (-112, 1012), (74, 984), (94, 916), (240, 928)]),
        ("campuslaan", "Campuslaan", [(222, 868), (352, 836), (440, 862), (486, 742), (426, 658)]),
        ("noorderstraat", "Noorderstraat", [(-308, -252), (-346, -372), (-262, -428), (-130, -446), (0, -420), (98, -450)]),
        ("papaverweg", "Papaverweg", [(-130, -446), (-112, -530), (-160, -604), (-62, -650), (32, -612)]),
        ("meeuwenlaan", "Meeuwenlaan", [(96, -478), (190, -540), (292, -506), (306, -446), (396, -430), (386, -360)]),
        # Villages that the city hasn't reached yet.
        ("sloterdorp-zuid", "Kerkpad", [(-1130, 26), (-1118, 104), (-1206, 150), (-1262, 28)]),
        ("sloterdorp-noord", "Achterweg", [(-1190, 28), (-1200, -58), (-1090, -74), (-1062, 24)]),
        ("oosterdorp", "Molenpad", [(1232, 350), (1244, 266), (1332, 272), (1350, 362)]),
        ("noorddorp", "Kerkebuurt", [(56, -790), (-40, -812), (-60, -902), (128, -908)]),
    ]:
        plan.add(key, name, "cityStreet", line, trim=True)

    neighbourhoods = cut_up(plan)
    c.add_streets(plan)
    c.one_way_streets(("straat", "steeg"), 0.8)

    # The canals run into the river, the moat and each other.
    for canal, end, other in ((moat, False, river), (oude, False, river), (oude, True, moat), (nieuwe, True, river), (nieuwe, False, oude), (kromme, True, river), (kromme, False, oude), (dock, False, river)):
        canal.runs_into(other, end)
    waters = [moat, oude, nieuwe, kromme, dock, river]
    ground(neighbourhoods, waters, plan)
    c.add_rows(neighbourhoods, ROWS, SHOPS, RIBBONS, SPECIAL, store="GemberMarket Lindervoort")


def south_at(line, x):
    p, q = next((p, q) for p, q in zip(line, line[1:]) if p[0] <= x <= q[0])
    return p[1] + (q[1] - p[1]) * (x - p[0]) / (q[0] - p[0])


def quays(plan, water, name):
    for side, end in ((-1, "links"), (1, "rechts")):
        plan.add(f"{water.id}-{end}", name, "oldTown", beside(water.line, side * c.QUAY), trim=True)


# --- The neighbourhoods: a point in each, and what it is like.
NEIGHBOURHOODS = [
    # (id, a point in it, how it is cut up, how it is built)
    ("zeeheldenbuurt", (-580, -120), ("grid", 6, 60, 110), "tall"),
    ("westergasfabriek", (-745, -110), None, "park"),
    ("oud-west", (-580, 200), ("grid", 76, 62, 130), "tall"),
    ("helmersbuurt", (-480, 400), ("grid", 129, 60, 120), "tall"),
    ("baarsjes", (-720, 90), ("grid", 98, 64, 150), "tall"),
    ("vondelpark", (-310, 540), None, "park"),
    ("museumkwartier", (-120, 520), ("grid", 12, 64, 140), "tall"),
    ("pijp", (0, 680), ("grid", 97, 58, 150), "tall"),
    ("frederiksplein", (330, 560), ("grid", 60, 62, 130), "tall"),
    ("oosterpark", (470, 300), None, "park"),
    ("indische-buurt", (610, 430), ("grid", 40, 60, 120), "tall"),
    ("plantage", (620, 130), ("grid", 32, 62, 110), "tall"),
    ("kadijken", (620, -90), ("grid", -68, 60, 110), "tall"),
    ("zeeburg", (740, -20), ("grid", -66, 66, 120), "low"),
    ("watergraafsmeer", (1000, 240), ("grid", 30, 66, 120), "low"),
    ("tuindorp-west", (-880, 150), ("grid", 72, 66, 130), "low"),
    ("tuindorp-zuid", (-740, 640), ("grid", 20, 66, 120), "low"),
    ("rivierenbuurt", (0, 860), ("grid", 5, 84, 170), "flats"),
    ("zuidas", (340, 780), ("grid", 20, 100, 120), "offices"),
    ("noord-west", (-100, -370), ("grid", -8, 62, 120), "low"),
    ("noord-achter", (-40, -520), ("grid", -6, 64, 130), "low"),
    ("noord-oost", (250, -440), ("grid", 14, 62, 120), "low"),
    ("sloterdorp-zuid", (-1180, 80), None, "low"),
    ("sloterdorp-noord", (-1130, -20), None, "low"),
    ("oosterdorp", (1290, 310), None, "low"),
    ("noorddorp", (10, -860), None, "low"),
]


def cut_up(plan):
    """Cuts every neighbourhood into blocks; gives (id, outline, style) for each, the old town's blocks last."""
    points, joins = plan.build()
    blocks = faces(points, joins)
    cutter = Cutter(plan, 5)
    cutter.ends = [points[v] for v in joins if len(joins[v]) > 2]
    done = []
    for name, seed, how, style in NEIGHBOURHOODS:
        block = next((b for b in blocks if c.inside(b, seed)), None)
        assert block is not None, f"no streets all round {name}"
        assert size_of(block) < 400000, f"{name} isn't closed in"
        blocks.remove(block)
        if how:
            _, angle, width, length = how
            cutter.grid(block, angle, width, length, STREETS[len(done) % len(STREETS)], bend=0 if style in ("tall", "offices") else 7)
        done.append((name, block, style))
    old = [b for b in blocks if c.inside(OLD_TOWN, middle_of(b)) and size_of(b) > 1500 and c.to_line(RIVER, middle_of(b)) > 60]
    for block in sorted(old, key=lambda b: (round(middle_of(b)[0]), round(middle_of(b)[1]))):
        style = "square" if c.inside(block, (40, -72)) else "old"
        if style == "old" and not is_canal(block):
            for piece in cutter.crooked(block, 9000, LANES[len(done) % len(LANES)]):
                done.append(("oud", piece, "market" if c.inside(piece, (-310, 130)) or c.inside(piece, (330, 140)) else "old"))
        elif style == "square":
            done.append(("dam", block, style))
    return done


OLD_TOWN = [(-402, -220), (-404, 72), (-376, 142), (-318, 214), (-236, 262), (-130, 306), (-20, 326), (70, 330), (150, 312), (240, 292), (302, 240), (340, 178), (408, 50), (430, -60), (430, -340)]
STREETS = ["Trompstraat", "Evertsenstraat", "Kinkerstraat", "Jan Evertsenstraat", "Helmersstraat", "Parkweg", "Vermeerstraat", "Albert Cuypstraat", "Weteringstraat", "Javastraat"]
LANES = ["Korte Steeg", "Bakkerssteeg", "Wolstraat", "Spuistraat", "Gasthuissteeg", "Nes", "Torensteeg", "Vijzelstraat", "Papenstraat", "Oudezijds"]


def is_canal(block):
    """Whether a block is the ground between two quays, which is the canal itself."""
    at = middle_of(inset(block, 2))
    return any(c.to_line(curve(line), at) < 14 for line in (OUDE_GRACHT, NIEUWE_GRACHT, KROMME_GRACHT))


def ground(neighbourhoods, waters, plan):
    """The areas: the old town, the neighbourhoods, the parks and squares, and the water."""
    def add(area_id, kind, name, polygon):
        c.areas.append({"id": area_id, "kind": kind, "name": name, "polygon": [c.rounded(p) for p in polygon]})

    # The old town ends at the Singel; between that and the moat lies the green where the walls stood.
    singel = [p for p in next(line[3] for line in plan.lines if line[0] == "singel") if p[1] > -140]
    add("centrum", "oldTown", "Lindervoort", beside(singel, 7) + [(418, -30), (404, -250), (206, -236), (-50, -182), (-220, -152), (-412, -156)])
    for k, (name, block, style) in enumerate(neighbourhoods):
        if style in ("tall", "flats", "offices"):
            add(name, "suburb", name, block)
        elif style == "low":
            add(name, "village", name, block)
        elif style == "park":
            add(name, "park", name, inset(block, 10))
        elif style in ("square", "market"):
            add(name if style == "square" else f"plein-{k}", "square", "Dam" if style == "square" else "Nieuwmarkt", inset(block, 6))
    for water in waters:
        c.areas.append({"id": water.id, "kind": "water", "name": water.name, "polygon": [list(p) for p in water.polygon()]})


SHOPS = ("breestraat", "nieuwstraat", "haarlemmerstraat", "kerkstraat", "overtoom-oud", "dam-noord", "kade")
ROWS = {
    "old": ("canalHouse", 6, 13, {"shortest": 6}),
    "tall": ("terrace", 7, 12, {"shortest": 8, "longest": 75}),
    "low": ("terrace", 11, 10, {"shortest": 10, "longest": 42, "gap": 7}),
    "flats": ("terrace", 15, 13, {"shortest": 30, "longest": 62, "gap": 26}),
    "offices": ("office", 17, 22, {"shortest": 20, "longest": 32, "gap": 24}),
}
# Where the old roads have houses along them outside the neighbourhoods: (x, y, radius) by road.
RIBBONS = {
    "westerweg": [(-1060, 20, 260)],
    "overtoom": [(-820, 860, 170)],
    "zuiderweg": [(240, 1040, 130)],
    "oosterweg": [(1130, 340, 300)],
    "noordweg": [(60, -780, 260)],
    "noorderkade": [(-560, -270, 260)],
    "ringbaan-zuid": [(-600, 560, 120)],
}
SPECIAL = [
    # (lot, kind, a point it stands at, setback, depth, width, site)
    ("paleis", "shopWithHomes", (110, -78), 6, 20, 34, ""),
    ("oude-kerk", "canalHouse", (-90, 10), 6, 51, 29, ""),
    ("wester-kerk", "canalHouse", (-330, 90), 6, 51, 29, ""),
    ("zuider-kerk", "canalHouse", (170, 90), 6, 51, 29, ""),
    ("supermarkt", "store", (40, 200), 6, 20, 38, "supermarkt"),
]
