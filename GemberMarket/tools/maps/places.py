"""Draws the places that the film's tour of the region passes, round the store in each: game/world/maps/<place>.json.

The region plan (region_plan.py) says where these places lie, which roads reach them and how far they will spread. What
is drawn here is the part that a camera sees that follows the van to the store (QUESTIONS.md, Q66):
- Noordijk, a village at a crossroads, with a green and a church. The store has a yard behind it, on a lane (Achterom);
- the outlet centre: shops in rows like a made-up village, big halls, car parks. The store has docks at the back, on a
  service road that goes round one way;
- Zeeduin, a seaside town: a crooked old fishing village, a boulevard with hotels, dunes on both sides;
- Gembermond, a harbour city: two old harbours, warehouses on the quays, terraces and flats round them;
- Hoge Dijk, a long village on an old dike, with a canal beside it and fields behind the houses.
The sixth, Lindervoort, is the city that city.py draws.

They are only for looking at: no scenario uses them, and nothing is simulated on them. They are generated: change this
script and run it again from the GemberMarket folder:

    python3 tools/maps/places.py

Coordinates are metres, x east and y south, drawn with the tools in draw.py. (0, 0) is the place's node on the region's
map or plan; ORIGINS says where that is.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import draw as c  # noqa: E402
from draw import Cutter, Plan, Water, along, beside, curve, eased, faces, inset, middle_of, size_of  # noqa: E402

FOLDER = os.path.join(c.ROOT, "game", "world", "maps")

# Where each place's (0, 0) lies in the region.
ORIGINS = {"noordijk": (900, -6000), "outlet": (800, -10900), "zeeduin": (-23250, -14500), "gembermond": (-22000, -9700), "hogedijk": (-9400, -6400)}

# How the pieces of a place are built: the kind of lot, the distance from the street's middle, the depth, and how a
# row is cut up.
ROWS = {
    "old": ("canalHouse", 6, 12, {"shortest": 6, "longest": 60}),
    "fishing": ("terrace", 6.5, 8, {"shortest": 7, "longest": 26, "gap": 3}),
    "centre": ("shopWithHomes", 9, 11, {"shortest": 9, "longest": 17, "gap": 4}),
    "shops": ("shopWithHomes", 8, 12, {"shortest": 9, "longest": 60}),
    "outlet": ("shopWithHomes", 7, 15, {"shortest": 12, "longest": 46, "gap": 7}),
    "tall": ("terrace", 7, 12, {"shortest": 8, "longest": 75}),
    "low": ("terrace", 11, 10, {"shortest": 10, "longest": 34, "gap": 7}),
    "pairs": ("terrace", 12, 10, {"shortest": 9, "longest": 14, "gap": 9}),
    "flats": ("terrace", 15, 13, {"shortest": 30, "longest": 62, "gap": 26}),
    "hotels": ("office", 12, 17, {"shortest": 18, "longest": 40, "gap": 9}),
    "rebuilt": ("shopWithHomes", 9, 14, {"shortest": 14, "longest": 60, "gap": 8}),
    "warehouses": ("office", 9, 18, {"shortest": 16, "longest": 34, "gap": 6}),
    "halls": ("bigBox", 12, 34, {"shortest": 34, "longest": 78, "gap": 16}),
}

# The yards behind the stores and the car parks, by place: areas on the map, and ground that no house takes.
yards = {}
parking = {}


def start():
    for things in (c.nodes, c.node_pos, c.segments, c.seg_line, c.areas, c.lots, c.sites):
        things.clear()


def write(map_id, name):
    os.makedirs(FOLDER, exist_ok=True)
    for k, polygon in enumerate(parking.get(map_id, []), 1):
        area(f"parkeerterrein-{k}", "carPark", "", polygon)
    for polygon in yards.get(map_id, []):
        area("laadplaats", "yard", "", polygon)
    c.dump(os.path.join(FOLDER, map_id + ".json"), [("id", map_id), ("name", name), ("placeholder", True)],
           [("nodes", c.nodes), ("segments", c.segments), ("areas", c.areas), ("lots", c.lots), ("sites", c.sites)])
    ways = sum(1 for s in c.segments if s.get("oneWay"))
    print(f"{map_id}: {len(c.nodes)} nodes, {len(c.segments)} segments ({ways} one-way), {len(c.areas)} areas, {len(c.lots)} lots")


def area(area_id, kind, name, polygon):
    c.areas.append({"id": area_id, "kind": kind, "name": name, "polygon": [c.rounded(p) for p in polygon]})


def cut_up(plan, pieces, seed, streets, crooked=9000):
    """Cuts the ground between the streets into neighbourhoods: (id, outline, style) for each. `pieces` are (id, a point
    in it, how it is cut up, style): ("grid", angle, width, length), "crooked", or None to leave it whole."""
    points, joins = plan.build()
    blocks = faces(points, joins)
    cutter = Cutter(plan, seed)
    cutter.ends = [points[v] for v in joins if len(joins[v]) > 2]
    done = []
    for name, at, how, style in pieces:
        block = next((b for b in blocks if c.inside(b, at)), None)
        assert block is not None, f"no streets all round {name}"
        assert size_of(block) < 400000, f"{name} isn't closed in"
        blocks.remove(block)
        street = streets[len(done) % len(streets)]
        if how == "crooked":
            for piece in cutter.crooked(block, crooked, street):
                done.append((name, piece, style))
            continue
        if how:
            _, angle, width, length = how
            cutter.grid(block, angle, width, length, street, bend=0 if style in ("tall", "warehouses") else 7)
        done.append((name, block, style))
    return done


def tidy(share=0.0, kinds=("terrace",)):
    """Takes away the houses that a tight bend folded over, and here and there one more, so that a row isn't endless.
    `share` is how many go, or a function of a house's place."""
    pick = random.Random(41)

    def folded(polygon):
        ring = list(zip(polygon, polygon[1:] + polygon[:1]))
        half = len(polygon) // 2
        wanted = c.length_of(polygon[:half]) * c.dist(polygon[0], polygon[-1])
        return (size_of(polygon) < 0.7 * wanted
                or any(c.crossing(*a, *b) for i, a in enumerate(ring) for j, b in enumerate(ring) if 1 < j - i < len(ring) - 1))

    c.lots[:] = [l for l in c.lots if "site" in l or not l["id"].startswith(("rij", "lint"))
                 or not (folded(l["polygon"]) or (l["kind"] in kinds and pick.random() < (share(middle_of(l["polygon"])) if callable(share) else share)))]


def behind_store(place, bay, *car_parks):
    """What lies behind the store: a loading bay at its back door and a car park beside it, each a polygon of points
    (u, n) in metres from the middle of the back wall: u to the right as seen from behind, n away from the wall."""
    polygon = next(l for l in c.lots if l.get("site") == "supermarkt")["polygon"]
    half = len(polygon) // 2
    front, (left, right) = middle_of(polygon[:half]), (polygon[-1], polygon[half])
    middle = ((left[0] + right[0]) / 2, (left[1] + right[1]) / 2)
    long = c.dist(left, right)
    u = ((right[0] - left[0]) / long, (right[1] - left[1]) / long)
    n = (-u[1], u[0])
    if (middle[0] - front[0]) * n[0] + (middle[1] - front[1]) * n[1] < 0:
        u, n = (-u[0], -u[1]), (-n[0], -n[1])
    if u[0] * n[1] - u[1] * n[0] < 0:
        u = (-u[0], -u[1])

    def at(point):
        return (middle[0] + u[0] * point[0] + n[0] * point[1], middle[1] + u[1] * point[0] + n[1] * point[1])

    yards[place] = [[at(q) for q in bay]]
    parking[place] = [[at(q) for q in park] for park in car_parks]
    return yards[place] + parking[place]


def store_at(point, name):
    """The store's stop for the map: the nearer end of the street that it faces."""
    site = next(s for s in c.sites if s["id"] == "supermarkt")
    faced = next(l for l in c.lots if l.get("site") == "supermarkt")["faces"]
    street = next(s for s in c.segments if s["id"] == faced)
    site["name"] = name
    site["node"] = min((street["from"], street["to"]), key=lambda n: c.dist(c.node_pos[n], point))


# --- Noordijk: a village at a crossroads.
def noordijk():
    start()
    plan = Plan()
    plan.add("noordweg", "Noordweg", "mainRoad", curve([(-140, 2400), (-62, 1300), (-26, 640), (-10, 320), (0, 0)], 40))
    plan.add("molendijk", "Molendijk", "cityStreet", curve([(0, 0), (-120, -26), (-250, -80), (-380, -96), (-500, -120)], 25))
    plan.add("dijkweg", "Dijkweg", "cityStreet", curve([(-500, -120), (-800, -40), (-1300, 90), (-2400, 300)], 60))
    plan.add("nieuwlandseweg", "Nieuwlandseweg", "mainRoad", curve([(-500, -120), (-1080, -585), (-1720, -890), (-2500, -1300)], 60))
    plan.add("dorpsstraat", "Dorpsstraat", "cityStreet", curve([(0, 0), (110, 6), (220, -20), (330, -36), (450, -80)], 25))
    plan.add("beekdalseweg", "Beekdalseweg", "mainRoad", curve([(450, -80), (1100, -400), (1900, -800), (2600, -1100)], 60))
    plan.add("oosterdijk", "Oosterdijk", "mainRoad", curve([(450, -80), (900, 90), (1500, 330), (2400, 800)], 60))
    kerkweg = curve([(0, 0), (-16, -90), (4, -190), (-10, -300), (-20, -400), (-60, -560)], 22)
    plan.add("kerkweg", "Kerkweg", "cityStreet", kerkweg)
    plan.add("boskantseweg", "Boskantseweg", "mainRoad", curve([(-60, -560), (-130, -900), (-229, -1244), (-319, -1671), (-400, -2400)], 60))
    # The green, the streets behind the houses, and two small estates of the last century.
    plan.add("brink", "Brink", "cityStreet", eased([(-100, -22), (-92, -70), (-60, -112), (-12, -112)], 12), trim=True)
    plan.add("achterom", "Achterom", "cityStreet", eased([(-3, -250), (62, -254), (74, -300), (66, -352), (-14, -350)], 10), trim=True)
    plan.add("schoolstraat", "Schoolstraat", "cityStreet", eased([(-3, -150), (70, -146), (150, -160), (196, -110), (214, -18)], 14), trim=True)
    plan.add("molenkamp", "Molenkamp", "cityStreet", eased([(-262, -83), (-268, -170), (-230, -262), (-120, -276), (-8, -270)], 16), trim=True)
    plan.add("kampstraat", "Kampstraat", "cityStreet", eased([(-278, -158), (-150, -176), (-108, -288)], 14), trim=True)
    plan.add("boomgaard", "Boomgaard", "cityStreet", eased([(140, 0), (156, 96), (110, 170), (-6, 176)], 16), trim=True)
    plan.add("perenlaan", "Perenlaan", "cityStreet", eased([(152, 74), (80, 86), (-2, 78)], 10), trim=True)
    c.add_streets(plan)

    area("dorp", "village", "Noordijk", [(-330, -150), (-318, -230), (-250, -318), (-90, -322), (-60, -420), (16, -426), (40, -392), (120, -385), (126, -250), (230, -205), (262, -90), (360, -84),
                                        (372, 10), (232, 26), (206, 130), (140, 214), (-48, 222), (-58, 40), (-190, -4), (-300, -40)])
    area("brink-groen", "park", "Brink", inset([(-86, -28), (-80, -66), (-54, -98), (-22, -100), (-8, -60), (-14, -14)], 4))
    c.areas.append({"id": "molenvliet", "kind": "water", "name": "Molenvliet",
                    "polygon": [c.rounded(p) for p in beside(curve([(-2600, 330), (-900, 190), (-420, 60), (-200, 130), (-40, 262), (240, 300), (700, 200), (2600, 420)], 40), 5)
                                + beside(curve([(-2600, 330), (-900, 190), (-420, 60), (-200, 130), (-40, 262), (240, 300), (700, 200), (2600, 420)], 40), -5)[::-1]]})
    centre = [(-60, -30), (-40, -130), (-40, -385), (40, -385), (40, -30), (190, -40), (190, 40), (-60, 40)]
    pieces = [("centrum", centre, "centre"), ("molenkamp", [(-262, -83), (-268, -170), (-230, -262), (-120, -276), (-8, -270), (-3, -150), (-100, -22)], "low"),
              ("dorp", c.areas[0]["polygon"], "pairs")]
    c.add_rows(pieces, ROWS, (), {"molendijk": [(-380, -90, 150)], "dorpsstraat": [(400, -60, 90)], "noordweg": [(-20, 300, 130)], "kerkweg": [(-40, -470, 80)], "boskantseweg": [(-90, -680, 90)]},
               [("supermarkt", "store", (18, -302), 10, 20, 44, "supermarkt"), ("dorpskerk", "shopWithHomes", (-104, -128), 9, 34, 24, "")],
               keep=lambda: behind_store("noordijk", [(1, -0.6), (20.3, -0.6), (20.3, 46), (10, 46.4), (10, 14), (1, 14)],
                                         [(-23, 3), (-0.5, 3), (-0.5, 15.5), (8.5, 15.5), (8.5, 46), (0, 45), (-15, 42), (-25, 36), (-25, 14)]))
    tidy(lambda p: 0.04 + 0.35 * min(1, c.dist(p, (0, -100)) / 520) ** 2)
    store_at((0, -302), "GemberMarket Noordijk")
    write("noordijk", "Noordijk")


# --- The outlet centre: rows of shops like a village that never was, halls and car parks.
def outlet():
    start()
    # The site lies askew: u along its long side, v across it, from its middle.
    turn = math.radians(-35)

    def at(u, v):
        return (1100 + u * math.cos(turn) - v * math.sin(turn), -700 + u * math.sin(turn) + v * math.cos(turn))

    def site(points):
        return [at(u, v) for u, v in points]

    plan = Plan()
    plan.add("linderweg", "Linderweg", "motorway", curve([(-3032, -1800), (-2210, -1331), (-1589, -950), (-624, -412), (-160, -90), (60, 60), (583, 464), (1062, 887), (1800, 1700), (2300, 2600)], 60))
    plan.add("boskantseweg", "Boskantseweg", "mainRoad", curve([(3, 800), (0, 420), (-14, 0), (-41, -274), (-116, -528), (-474, -1331), (-600, -1800)], 40))
    plan.add("outletlaan", "Outletlaan", "mainRoad", curve([(-41, -274), (180, -300), (430, -330)], 30) + [at(-470, 60)])
    # One road in, along the shops and round the car park. The service road behind everything goes one way.
    plan.add("outletweg", "Outletweg", "cityStreet", curve(site([(-470, 60), (-372, 112), (-190, 146), (30, 168), (214, 122), (292, 16)]), 9))
    plan.add("parkeerlaan", "Parkeerlaan", "cityStreet", curve(site([(-372, 112), (-404, 214), (-300, 300), (-80, 286), (120, 306), (288, 246), (300, 130), (292, 16)]), 9))
    plan.add("expeditieweg", "Expeditieweg", "cityStreet", curve(site([(292, 16), (420, -8), (462, -130), (400, -262), (240, -282), (90, -232), (-80, -258), (-226, -206), (-306, -160), (-410, -153), (-482, -84), (-470, 60)]), 9))
    # The made-up village: a crooked ring of shops, cut up by lanes.
    rand = [(-252, -70), (-190, -66), (-176, -148), (-40, -140), (-28, -188), (96, -194), (104, -120), (216, -112), (222, 24), (118, 34), (108, 104), (-70, 96), (-82, 58), (-250, 62)]
    plan.add("winkelrand", "Winkelpad", "oldTown", eased(site([(-251, 5)] + rand[::-1] + [(-251, 5)]), 9))
    plan.add("poortje", "Poortje", "oldTown", site([(-20, 98), (-30, 170)]), trim=True)
    plan.add("poort-oost", "Poortje", "oldTown", site([(219, -30), (300, 6)]), trim=True)
    plan.add("poort-west", "Poortje", "oldTown", eased(site([(-251, 0), (-320, 6), (-386, 106)]), 12), trim=True)
    pieces = cut_up(plan, [("dorp", at(-10, -30), "crooked", "outlet")], 4, ["Grutterspad", "Weverspad", "Leerpad", "Tinnepad"], crooked=9500)
    c.add_streets(plan, one_way=("expeditieweg",))

    area("outlet", "businessPark", "Outlet centre", site([(-522, -150), (-430, -236), (-250, -262), (-80, -312), (90, -290), (250, -336), (420, -318), (506, -150), (486, 30), (470, 190), (330, 286), (130, 350), (-90, 330), (-320, 346), (-452, 230),
                                                          (-424, 128), (-520, 92)]))
    square = min(pieces, key=lambda piece: c.dist(middle_of(piece[1]), at(-10, -30)))
    pieces.remove(square)
    area("marktplein", "square", "Marktplein", inset(square[1], 6))
    lots = []

    def hall(lot_id, kind, corners, name=""):
        """A hall, its front along the first two corners."""
        polygon = site(corners)
        front = ((polygon[0][0] + polygon[1][0]) / 2, (polygon[0][1] + polygon[1][1]) / 2)
        entry = {"id": lot_id, "kind": kind, "faces": min(c.seg_line, key=lambda s: c.to_line(c.seg_line[s], front))}
        if name:
            entry["site"] = lot_id
            c.sites.append({"id": lot_id, "kind": "store", "name": name, "node": "", "lot": lot_id})
        entry["polygon"] = [c.rounded(p) for p in polygon]
        lots.append(entry)

    hall("supermarkt", "store", [(-316, -44), (-410, -40), (-414, -110), (-320, -114)], "GemberMarket Outlet")
    hall("sporthal", "bigBox", [(282, -52), (282, -196), (396, -206), (404, -60)])
    hall("tuincentrum", "bigBox", [(342, 176), (338, 48), (446, 40), (450, 172)])
    # Behind the store the trucks' docks and the van's door take half of the width; the staff park beside them.
    yards["outlet"] = [site([(-320, -113), (-371, -111), (-372, -149), (-322, -152)])]
    parking["outlet"] = [site([(-356, 136), (-190, 164), (20, 186), (212, 142), (276, 60), (284, 130), (272, 232), (118, 288), (-80, 268), (-292, 282), (-384, 210)]), site([(-420, -28), (-320, -32), (-300, 40), (-366, 86), (-440, 50)]),
                         site([(-374, -114), (-413, -112), (-414, -145), (-392, -147), (-374, -148)])]
    outside = site([(-290, -104), (-222, -104), (-206, -182), (-66, -176), (-58, -222), (130, -230), (140, -154), (252, -146), (256, 60), (150, 68), (142, 138), (-104, 130), (-114, 92), (-288, 96)])
    c.add_rows(pieces + [("rand", outside, "outlet")], ROWS, (), {}, (), first=lots, keep=yards["outlet"] + parking["outlet"])
    c.lots[:] = [l for l in c.lots if not l["id"].startswith("rij-expeditieweg")]
    tidy()
    store_at(at(-360, -10), "GemberMarket Outlet")
    write("outlet", "Outlet centre")


# --- Zeeduin: a fishing village that became a seaside town.
SHORE = curve([(60, -3500), (-160, -2500), (-420, -1500), (-650, -1000), (-770, -620), (-836, -300), (-880, 0), (-1000, 260), (-1170, 420), (-1400, 880), (-1800, 1500), (-2350, 2500), (-2800, 3500)], 40)


def under_roads(points, reach=34):
    """An area's edge, moved under the middle of the road that it runs along, so that no strip is left between them."""
    result = []
    for (ax, ay), (bx, by) in zip(points, points[1:] + points[-1:]):
        steps = max(1, int(math.dist((ax, ay), (bx, by)) / 9)) if math.dist((ax, ay), (bx, by)) < 260 else 1
        for i in range(steps):
            p = (ax + (bx - ax) * i / steps, ay + (by - ay) * i / steps)
            best = (reach, p)
            for line in c.seg_line.values():
                for (px, py), (qx, qy) in zip(line, line[1:]):
                    square = (qx - px) ** 2 + (qy - py) ** 2
                    if square > 0:
                        t = min(1, max(0, ((p[0] - px) * (qx - px) + (p[1] - py) * (qy - py)) / square))
                        at = (px + (qx - px) * t, py + (qy - py) * t)
                        best = min(best, (math.dist(p, at), at))
            if not result or math.dist(result[-1], best[1]) > 2:
                result.append(best[1])
    return result


def zeeduin():
    start()
    plan = Plan()
    plan.add("zeeduinseweg", "Zeeduinseweg", "mainRoad", curve([(-229, 2203), (-193, 1400), (-146, 1000), (-90, 620), (-34, 330), (-24, 150), (0, 0)], 30))
    plan.add("veerweg", "Veerweg", "mainRoad", curve([(0, 0), (41, -203), (94, -372), (221, -632), (395, -914), (440, -1100), (394, -1404), (328, -1700)], 30))
    plan.add("linderzijlseweg", "Linderzijlseweg", "mainRoad", curve([(41, -203), (330, -420), (700, -760), (1266, -1282), (1950, -1900)], 40))
    plan.add("lindermeerweg", "Lindermeerweg", "mainRoad", curve([(0, 0), (150, -18), (420, 6), (800, -14), (1331, 0), (2400, -80)], 30))
    # The old village: lanes that lead to where the boats were pulled ashore.
    plan.add("kerkstraat", "Kerkstraat", "oldTown", eased([(0, 0), (-66, -22), (-120, -8), (-196, -30), (-262, -18), (-318, -40)], 9), trim=True)
    plan.add("dorpsweg", "Dorpsweg", "oldTown", eased([(-24, 140), (-96, 120), (-150, 138), (-226, 112), (-300, 120)], 9), trim=True)
    plan.add("noorderbuurt", "Noorderbuurt", "oldTown", eased([(38, -190), (-30, -166), (-104, -178), (-180, -150), (-262, -172), (-330, -150)], 9), trim=True)
    plan.add("vissersstraat", "Vissersstraat", "oldTown", eased([(-104, -178), (-112, -96), (-120, -8), (-132, 60), (-150, 138)], 9))
    plan.add("westerbuurt", "Westerbuurt", "cityStreet", curve([(-358, -290), (-330, -150), (-318, -40), (-300, 120), (-346, 222)], 25))
    # Through the dunes to the sea, where the hotels stand.
    boulevard = [p for p in beside(SHORE, -108) if -330 < p[1] < 330]
    plan.add("strandweg", "Strandweg", "cityStreet", curve([(-318, -40), (-450, -82), (-600, -34), (-700, -46), (-770, -10)], 25), trim=True)
    plan.add("boulevard", "Boulevard", "cityStreet", boulevard)
    plan.add("zeestraat", "Zeestraat", "cityStreet", eased([(-330, -150), (-440, -200), (-540, -176), (-640, -236), (-735, -224)], 20), trim=True)
    plan.add("achterduin", "Achterduin", "cityStreet", eased([(-366, -56), (-372, -120), (-376, -170)], 8), trim=True)
    plan.add("badhuisweg", "Badhuisweg", "cityStreet", eased([(-560, -46), (-570, 40), (-656, 96), (-700, 190), (-880, 212)], 20), trim=True)
    # The neighbourhoods inland, as far as the dunes let them.
    plan.add("helmstraat", "Helmstraat", "cityStreet", eased([(-358, -290), (-300, -400), (-196, -372), (-140, -520), (-20, -560), (60, -500), (150, -510)], 20), trim=True)
    plan.add("oostduinlaan", "Oostduinlaan", "cityStreet", eased([(230, -340), (350, -262), (316, -170), (420, -120), (404, 0)], 20), trim=True)
    plan.add("duindoornlaan", "Duindoornlaan", "cityStreet", eased([(270, -8), (324, 100), (236, 150), (262, 286), (128, 322), (76, 430), (-52, 420)], 20), trim=True)
    plan.add("zuiderduin", "Zuiderduinlaan", "cityStreet", eased([(-346, 222), (-268, 322), (-306, 430), (-176, 466), (-150, 590), (-84, 596)], 20), trim=True)

    streets = ["Schelpenpad", "Meeuwenstraat", "Kokkelstraat", "Helmgrasstraat", "Reddingsweg", "Garnalenstraat", "Strandloperstraat"]
    pieces = cut_up(plan, [
        ("noord-dorp", (-60, -90), "crooked", "fishing"),
        ("west-dorp", (-220, -90), "crooked", "fishing"),
        ("zuid-dorp", (-70, 60), "crooked", "fishing"),
        ("zuidwest-dorp", (-220, 50), "crooked", "fishing"),
        ("badplaats", (-480, -130), ("grid", 82, 70, 160), "tall"),
        ("achterduin", (-345, -110), None, "tall"),
        ("badplaats-zuid", (-690, 60), ("grid", 24, 70, 160), "low"),
        ("helmbuurt", (-150, -290), ("grid", 14, 72, 140), "low"),
        ("oostduin", (180, -110), ("grid", 40, 76, 150), "low"),
        ("duindoorn", (150, 100), ("grid", 80, 74, 150), "low"),
        ("dorpsweg-zuid", (-180, 230), ("grid", -4, 74, 150), "low"),
    ], 8, streets, crooked=6500)
    c.add_streets(plan)
    c.one_way_streets(("steeg",))

    area("centrum", "oldTown", "Zeeduin", [(12, 10), (44, -196), (-104, -190), (-262, -184), (-342, -162), (-330, -40), (-312, 132), (-226, 124), (-150, 150), (-30, 152)])
    for name, block, style in pieces:
        if style in ("low", "tall"):
            area(name, "suburb", name, block)
    # The sand reaches the boulevard's pavement; beyond the town the dunes come further forward.
    foot = [(x + 78 + 6 * math.sin(y / 60) + 21 * max(0.0, 1 - max(0.0, abs(y) - 250) / 110), y) for x, y in SHORE]
    area("zee", "water", "Zee", [(-4200, -3500)] + SHORE + [(-4200, 3500)])
    area("strand", "beach", "Strand", SHORE + foot[::-1])
    # The dunes reach round the town and between its older part and the resort.
    north, south = [p for p in foot if p[1] <= -330], [p for p in foot if p[1] >= 330]
    area("duinen-noord", "dunes", "Noorderduinen", north + under_roads([(-722, -318), (-722, -236), (-640, -250), (-540, -190), (-440, -214), (-346, -170), (-372, -290), (-306, -416), (-206, -390), (-150, -534), (-20, -576), (60, -516), (140, -524), (196, -640),
                                                               (330, -900), (300, -1500), (300, -2500), (420, -3500)]))
    area("duinen-zuid", "dunes", "Zuiderduinen", south + under_roads([(-900, 3500), (-660, 2500), (-340, 1500), (-240, 1000), (-170, 700), (-160, 604), (-190, 480), (-320, 444), (-282, 324), (-362, 226), (-316, 116), (-334, -30), (-450, -68), (-548, -36), (-556, 48), (-642, 104), (-690, 204), (-860, 226), (-960, 330)]))
    square = min((p for p in pieces if p[0] == "zuid-dorp"), key=lambda p: c.dist(middle_of(p[1]), (-92, 40)))
    pieces.remove(square)
    area("vissersplein", "square", "Vissersplein", inset(square[1], 6))
    front = beside(boulevard, -34)
    c.add_rows([("boulevard", boulevard + front[::-1], "hotels")] + pieces, ROWS, ("kerkstraat", "dorpsweg"),
               {"veerweg": [(230, -660, 130)], "lindermeerweg": [(560, 0, 130)], "zeeduinseweg": [(-100, 720, 130)], "strandweg": [(-640, -40, 90)]},
               [("supermarkt", "store", (-412, -90), 9, 20, 44, "supermarkt"), ("zeekerk", "canalHouse", (-160, -44), 6, 40, 24, "")], quays="nooit",
               keep=lambda: behind_store("zeeduin", [(-21.4, -0.6), (4, -0.6), (4, 11.5), (-16, 13)], [(5.5, 2.5), (35.5, 0.5), (43, 16.5), (10, 23), (5.5, 13)]))
    tidy(0.06)
    store_at((-412, -70), "GemberMarket Zeeduin")
    write("zeeduin", "Zeeduin")


# --- Gembermond: a harbour city.
def gembermond():
    start()
    estuary = Water("gembermonding", "Gember", curve([(-3000, 2120), (-1300, 2170), (0, 2210), (1500, 2380), (3000, 2620)], 60), 230)
    buiten = Water("buitenhaven", "Buitenhaven", curve([(-1420, 2300), (-1190, 1760), (-985, 1250), (-830, 850), (-764, 560), (-800, 330)], 30), 62)
    oude = Water("oude-haven", "Oude Haven", curve([(-826, 830), (-650, 706), (-506, 596), (-402, 450), (-372, 300), (-292, 170), (-266, 30), (-296, -90)], 24), 22)
    handels = Water("handelshaven", "Handelshaven", curve([(-985, 1250), (-760, 1130), (-520, 1000), (-260, 936), (0, 902)], 30), 45)

    plan = Plan()
    plan.add("zeeduinseweg", "Zeeduinseweg", "mainRoad", curve([(0, 0), (-110, -130), (-250, -270), (-430, -480), (-663, -716), (-1025, -1161), (-1251, -1524), (-1400, -1900), (-1479, -2597)], 30))
    plan.add("mondseweg", "Mondseweg", "mainRoad", curve([(-157, 4235), (286, 3251), (717, 2582), (974, 2089), (1023, 1846), (993, 1581), (700, 1000), (526, 778), (144, 413), (-49, 197), (-90, 110), (-70, 40), (0, 0)], 30))
    plan.add("oosterweg", "Oosterweg", "mainRoad", curve([(0, 0), (124, -14), (303, -11), (791, 38), (1533, 150), (3000, 400)], 30))

    # The quays: round the old harbour, along the outer harbour and round the trade harbour.
    east = [p for p in beside(oude.line, 33) if p[0] > -690]
    west = [p for p in beside(oude.line, -33) if p[0] > -650]
    plan.add("oude-kade", "Oude Kade", "oldTown", eased(west[::2] + [(-346, -104), (-330, -130), (-272, -130), (-250, -100)] + east[::-2], 7))
    plan.add("havenhoofd", "Havenhoofd", "cityStreet", eased([east[0], (-742, 846), (-792, 1000), (-742, 1052)], 12) + [p for p in beside(handels.line, -59) if -700 < p[0] < 0]
             + [(52, 838), (62, 900), (52, 962)] + [p for p in beside(handels.line, 59)[::-1] if -860 < p[0] < 10])
    plan.add("visserskade", "Visserskade", "cityStreet", eased([west[0], (-684, 590), (-688, 540), (-716, 420), (-724, 300), (-770, 262), (-836, 268), (-874, 318), (-866, 430), (-842, 580), (-906, 850), (-1060, 1250), (-1200, 1600)], 14))
    # What is left of the old town, on both sides of its harbour.
    plan.add("voorstraat", "Voorstraat", "oldTown", eased([(-140, -160), (-172, -70), (-160, 30), (-182, 136), (-252, 246), (-276, 330), (-298, 440), (-352, 566), (-440, 690), (-520, 800), (-600, 960), (-660, 1075)], 10), trim=True)
    plan.add("havenstraat", "Havenstraat", "oldTown", [(-304, -130), (-322, -350)], trim=True)
    plan.add("westerstraat", "Westerstraat", "cityStreet", curve([(-415, -462), (-446, -280), (-430, -100), (-482, 60), (-566, 190), (-650, 250), (-726, 312)], 25), trim=True)
    plan.add("brugstraat", "Brugstraat", "oldTown", eased([(-566, 190), (-470, 262), (-372, 292), (-264, 288)], 10), trim=True)
    # The centre that was rebuilt after the war, with a wide street and goods streets behind the shops.
    boulevard = [(40, 297), (-10, 440), (-40, 600), (-66, 740), (-80, 862)]
    plan.add("boulevard", "Havenboulevard", "cityStreet", boulevard, trim=True)
    plan.add("kruisstraat", "Kruisstraat", "cityStreet", [(-10, 440), (-298, 424)], trim=True)
    plan.add("schippersstraat", "Schippersstraat", "cityStreet", [(-40, 600), (-392, 562)], trim=True)
    plan.add("expeditiestraat", "Expeditiestraat", "cityStreet", [(-82, 436), (-112, 592)], trim=True)
    plan.add("expeditiestraat-noord", "Expeditiestraat", "cityStreet", [(-24, 232), (-96, 330), (-104, 434)], trim=True)
    plan.add("havenlaan", "Havenlaan", "cityStreet", curve([(56, 846), (220, 880), (400, 850), (560, 812)], 25), trim=True)
    # The edges of the newer neighbourhoods.
    for key, name, line in [
        ("wilhelminastraat", "Wilhelminastraat", [(-250, -270), (-60, -322), (120, -296), (306, -300)]),
        ("noordersingel", "Noordersingel", [(-540, -594), (-470, -668), (-300, -612), (-262, -704), (-98, -650), (-60, -566), (74, -520), (110, -604), (236, -548), (300, -420), (306, -300), (348, -140), (330, -8)]),
        ("parklaan", "Parklaan", [(120, -296), (158, -160), (140, -14)]),
        ("westersingel", "Westersingel", [(-640, -692), (-746, -590), (-714, -470), (-838, -350), (-812, -190), (-944, -70), (-900, 110), (-836, 268)]),
        ("oosterlaan", "Oosterlaan", [(520, 8), (548, 160), (640, 290), (616, 480), (652, 640), (540, 792)]),
        ("vogellaan", "Vogellaan", [(850, 44), (876, 150), (950, 196), (900, 330), (780, 344), (640, 290)]),
        ("middellaan", "Middellaan", [(226, -12), (236, 130), (330, 210), (322, 330), (404, 420), (380, 640)]),
        ("oosterplein", "Tuinlaan", [(330, 210), (470, 190), (560, 178)]),
        ("duinzicht", "Duinzicht", [(-800, -870), (-704, -920), (-660, -1040), (-800, -1120), (-930, -1062)]),
        ("zuidhoek", "Zuidhoek", [(880, 1430), (1010, 1300), (930, 1190), (740, 1140)]),
        ("kanaallaan", "Kanaallaan", [(616, 480), (770, 520), (850, 640), (760, 800), (640, 920)]),
    ]:
        plan.add(key, name, "cityStreet", eased(line, 20), trim=True)

    streets = ["Trawlerstraat", "Ankerstraat", "Kabelstraat", "Tonnenstraat", "Zeilmakersstraat", "Loodsstraat", "Touwslagerstraat", "Reederijstraat", "Kompasstraat", "Peilstraat"]
    pieces = cut_up(plan, [
        ("oud-oost", (-205, 60), "crooked", "old"),
        ("oud-midden", (-320, 380), "crooked", "old"),
        ("oud-binnen", (-120, 60), "crooked", "old"),
        ("oud-west", (-390, 60), "crooked", "old"),
        ("vissersbuurt", (-560, 420), "crooked", "fishing"),
        ("winkels", (-60, 510), None, "rebuilt"),
        ("winkels", (-50, 330), None, "rebuilt"),
        ("winkels-west", (-200, 500), ("grid", 6, 66, 110), "rebuilt"),
        ("zuidkade", (-300, 740), ("grid", 8, 84, 130), "flats"),
        ("zuiderkwartier", (230, 680), ("grid", 43, 62, 130), "tall"),
        ("oosterkwartier", (100, 200), ("grid", 43, 62, 130), "tall"),
        ("tuinwijk", (400, 90), ("grid", 4, 72, 150), "low"),
        ("oosterwijk", (460, 380), ("grid", 82, 62, 140), "tall"),
        ("duinzicht", (-790, -990), ("grid", 25, 80, 150), "low"),
        ("zuidhoek", (880, 1290), ("grid", 60, 80, 150), "low"),
        ("vogelbuurt", (730, 190), ("grid", 60, 70, 120), "low"),
        ("kanaalbuurt", (700, 650), ("grid", 20, 86, 160), "flats"),
        ("stationsbuurt", (0, -170), ("grid", -4, 80, 130), "flats"),
        ("stadspark", (230, -160), None, "park"),
        ("noorderkwartier", (-60, -480), ("grid", -47, 62, 130), "tall"),
        ("westerkwartier", (-660, -200), ("grid", 72, 62, 140), "tall"),
    ], 6, streets, crooked=8200)
    c.add_streets(plan, one_way=("expeditiestraat", "expeditiestraat-noord"))
    c.one_way_streets(("straat", "steeg"), 0.8)

    for water, end in ((buiten, False),):
        water.runs_into(estuary, end)
    for water in (oude, handels):
        water.runs_into(buiten, False)
    area("centrum", "oldTown", "Gembermond", [(-140, -160), (-322, -350), (-425, -440), (-452, -280), (-436, -100), (-488, 60), (-572, 190), (-560, 330), (-650, 660), (-742, 846), (-780, 1010), (-612, 962), (-440, 690), (-352, 566), (-298, 440), (-262, 330), (-120, 330), (-24, 232), (-90, 110), (-70, 40), (0, 0)])
    for k, (name, block, style) in enumerate(pieces):
        if style == "park":
            area(name, "park", "Stadspark", inset(block, 10))
        elif style != "old":
            area(f"{name}-{k}", "suburb", name, block)
    for water in (oude, handels, buiten, estuary):
        c.areas.append({"id": water.id, "kind": "water", "name": water.name, "polygon": [list(p) for p in water.polygon()]})
    market = min((p for p in pieces if p[2] == "old"), key=lambda p: c.dist(middle_of(p[1]), (-215, 10)))
    pieces.remove(market)
    area("havenmarkt", "square", "Havenmarkt", inset(market[1], 6))

    # Warehouses on the quays of the trade harbour, halls on the far side of the outer harbour.
    north_quay = [p for p in beside(handels.line, -59) if -760 < p[0] < 60]
    south_quay = [p for p in beside(handels.line, 59) if -900 < p[0] < 60]
    fish_quay = [(-836, 268), (-874, 318), (-866, 430), (-842, 580), (-906, 850), (-1060, 1250), (-1200, 1600)]
    strips = [("handelskade", north_quay + beside(north_quay, -34)[::-1], "warehouses"), ("stapelkade", south_quay + beside(south_quay, 60)[::-1], "halls"), ("vishallen", fish_quay + beside(fish_quay, 70)[::-1], "halls")]
    c.add_rows(strips + pieces, ROWS, ("voorstraat", "boulevard", "havenstraat", "brugstraat"),
               {"zeeduinseweg": [(-760, -840, 190)], "oosterweg": [(1030, 70, 170)], "mondseweg": [(880, 1330, 330)]},
               [("supermarkt", "store", (-44, 516), 9, 24, 46, "supermarkt"), ("havenkerk", "canalHouse", (-215, 150), 6, 44, 26, "")], quays="oude-kade",
               keep=lambda: behind_store("gembermond", [(2, -0.6), (22, -0.6), (22, 32.8), (11, 32.8), (11, 13), (2, 13)],
                                         [(-23, 3), (0.5, 3), (0.5, 14.5), (9.5, 14.5), (9.5, 32), (-23, 32)]))
    tidy(0.02)
    store_at((-26, 516), "GemberMarket Gembermond")
    write("gembermond", "Gembermond")


# --- Hoge Dijk: a long village on an old dike.
def hogedijk():
    start()
    plan = Plan()
    plan.add("hoge-dijkweg", "Hoge Dijkweg", "mainRoad", curve([(-1210, 3200), (-1100, 2500), (-778, 1617), (-420, 900), (-180, 430), (0, 0), (185, -450), (529, -1370), (907, -2164), (1300, -2800)], 50))
    plan.add("polderweg", "Nieuwe Polderweg", "mainRoad", curve([(0, 0), (-260, -58), (-600, -170), (-1253, -343), (-1933, -548), (-2600, -800)], 40))
    # The old dike winds along the water that broke through it once.
    dike = curve([(-300, 672), (-352, 560), (-330, 430), (-268, 330), (-256, 210), (-304, 110), (-292, -10), (-236, -70), (-222, -170), (-168, -262), (-60, -330), (20, -420), (60, -560), (146, -640), (262, -652)], 18)
    plan.add("dorpsdijk", "Dorpsdijk", "cityStreet", dike, trim=True)
    plan.add("achterdijk", "Achterdijk", "cityStreet", eased([(-232, -118), (-160, -96), (-146, -160), (-160, -214), (-196, -216)], 10), trim=True)
    plan.add("kerkpad", "Kerkpad", "cityStreet", eased([min(dike, key=lambda p: c.dist(p, (-262, 270))), (-190, 262), (-126, 300)], 10))
    c.add_streets(plan)
    vaart = curve([(-420, 2600), (-372, 1500), (-348, 900), (-394, 700), (-398, 560), (-376, 428), (-312, 326), (-300, 214), (-350, 112), (-338, -26), (-284, -92), (-268, -186), (-204, -296), (-90, -368), (-24, -444), (14, -580),
                   (120, -690), (262, -712), (420, -900), (900, -1900), (1300, -2700)], 18)
    area("vaart", "water", "Ringvaart", beside(vaart, 7) + beside(vaart, -7)[::-1])
    built = [p for p in dike if -560 < p[1] < 600]
    area("dorp", "village", "Hoge Dijk", beside(built, 62) + beside(built, -58)[::-1])
    c.add_rows([("dorp", c.areas[-1]["polygon"], "pairs")], ROWS, (), {"polderweg": [(-560, -150, 260)], "hoge-dijkweg": [(-200, 480, 120), (300, -760, 140)]},
               [("supermarkt", "store", (-206, -170), 8, 20, 40, "supermarkt"), ("dijkkerk", "shopWithHomes", (-240, 256), 9, 30, 22, "")],
               keep=lambda: behind_store("hogedijk", [(-3, -0.6), (15, -0.6), (15.5, 5), (26.5, 27.5), (18.1, 33.1), (6.5, 15.6), (-3, 12)],
                                         [(-17.5, 3), (-4.5, 3), (-4.5, 13.5), (4.6, 17), (16, 33.6), (-2, 40.3)]))
    tidy(lambda p: min(0.55, 0.05 + 0.5 * (c.dist(p, (-250, 0)) / 560) ** 2))
    store_at((-222, -170), "GemberMarket Hoge Dijk")
    write("hogedijk", "Hoge Dijk")


if __name__ == "__main__":
    wanted = sys.argv[1:] or ["noordijk", "outlet", "zeeduin", "gembermond", "hogedijk"]
    for name in wanted:
        globals()[name]()
