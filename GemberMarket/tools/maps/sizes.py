"""Draws the 3D world's other two sizes: game/world/maps/village.json and game/world/maps/city.json.

The region's Centrum is a medium town. To show what a small and a large place look like with the same building
kit, this script draws two maps of their own, in the same map format:
- the village, Gemberbroek: a green (brink) where three roads meet, a small church, houses with gardens along
  the roads, a narrow canal (vaart) to the south, fields all round;
- the city, Lindervoort: a crooked old town between a river and a moat, neighbourhoods round it that each have streets
  of their own direction, and suburbs and villages at its edges. It has a script of its own, city.py.
They are only for looking at: no scenario uses them, and nothing is simulated on them.

They are generated: change this script and run it again from the GemberMarket folder:

    python3 tools/maps/sizes.py

Coordinates are metres, x east and y south, drawn with the tools in draw.py.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import city  # noqa: E402
import draw as c  # noqa: E402

FOLDER = os.path.join(c.ROOT, "game", "world", "maps")
HALF = dict(c.HALF_WIDTHS, oldTown=6.0, cityStreet=6.5)


def start():
    for things in (c.nodes, c.node_pos, c.segments, c.seg_line, c.areas, c.lots, c.sites):
        things.clear()


def write(map_id, name):
    os.makedirs(FOLDER, exist_ok=True)
    c.dump(os.path.join(FOLDER, map_id + ".json"), [("id", map_id), ("name", name), ("placeholder", True)],
           [("nodes", c.nodes), ("segments", c.segments), ("areas", c.areas), ("lots", c.lots), ("sites", c.sites)])
    print(f"{map_id}: {len(c.nodes)} nodes, {len(c.segments)} segments, {len(c.areas)} areas, {len(c.lots)} lots")


def area(area_id, kind, name, polygon):
    c.areas.append({"id": area_id, "kind": kind, "name": name, "polygon": [c.rounded(p) for p in polygon]})


def lot(lot_id, kind, faces, polygon, site=""):
    entry = {"id": lot_id, "kind": kind, "faces": faces}
    if site:
        entry["site"] = site
    entry["polygon"] = polygon
    c.lots.append(entry)


def piece(line, side, setback, depth, middle, width):
    """One lot beside a line, its middle `middle` metres along it: for a landmark or a store."""
    lo, hi = middle - width / 2, middle + width / 2

    def along(d):
        for p, q in zip(line, line[1:]):
            l = c.dist(p, q)
            if d <= l:
                return p, ((q[0] - p[0]) / l, (q[1] - p[1]) / l), d
            d -= l
        raise ValueError("beyond the line's end")

    def at(d, offset):
        p, (ux, uy), rest = along(d)
        return (p[0] + ux * rest - uy * side * offset, p[1] + uy * rest + ux * side * offset)

    ds = [lo + (hi - lo) * i / 4 for i in range(5)]
    return [c.rounded(at(d, setback)) for d in ds] + [c.rounded(at(d, setback + depth)) for d in reversed(ds)]


def rows(prefix, kind, segs, side, setback, depth, own=(), within=None, **kw):
    """Rows of buildings along each of the given segments."""
    for seg in segs:
        clear = c.Free(set(own) | {seg}, HALF)
        free = clear if within is None else (lambda p, clear=clear: clear(p) and within(p))
        for k, polygon in enumerate(c.rows_beside(c.seg_line[seg], side, setback, depth, free, **kw)):
            lot(f"{prefix}-{seg}-{'links' if side < 0 else 'rechts'}-{k + 1}", kind, seg, polygon)


# --- The village.
def village():
    start()
    for node_id, p in {
        "west": (-1500, 190), "brink-west": (-42, 10), "brink-oost": (44, -8), "brink-zuid": (6, 50), "oost": (1500, -330),
        "noord": (-330, -1400), "zuid": (190, 1500),
    }.items():
        c.add_node(node_id, p)
    c.add_segment("dorpsstraat-west", "Dorpsstraat", "west", "brink-west", "cityStreet", [(-820, 150), (-420, 66), (-260, 44), (-150, 18)])
    c.add_segment("brink-noord", "Brink", "brink-west", "brink-oost", "cityStreet", [(0, -4)])
    c.add_segment("dorpsstraat-oost", "Dorpsstraat", "brink-oost", "oost", "cityStreet", [(150, -14), (270, -44), (420, -78), (900, -240)])
    c.add_segment("brink-links", "Brink", "brink-zuid", "brink-west", "cityStreet", [(-22, 36)])
    c.add_segment("brink-rechts", "Brink", "brink-oost", "brink-zuid", "cityStreet", [(30, 26)])
    c.add_segment("kerkweg", "Kerkweg", "brink-west", "noord", "cityStreet", [(-58, -70), (-66, -190), (-96, -330), (-250, -800)])
    c.add_segment("vaartweg", "Vaartweg", "brink-zuid", "zuid", "cityStreet", [(12, 110), (14, 170), (22, 260), (30, 420), (150, 900)])

    # The village ends a garden's depth behind its houses: a star along the roads round the green.
    built = [c.seg_line["brink-noord"], c.seg_line["brink-links"], c.seg_line["brink-rechts"], [(-235, 40), (-150, 18), (-42, 10)],
             [(44, -8), (150, -14), (250, -39)], [(-42, 10), (-58, -70), (-64, -125)], [(6, 50), (12, 110), (14, 165)]]
    outline = []
    for a in range(0, 360, 4):
        reach = 40
        while any(c.to_line(line, (reach * math.cos(math.radians(a)), 15 + reach * math.sin(math.radians(a)))) < 46 for line in built):
            reach += 2
        outline.append((reach * math.cos(math.radians(a)), 15 + reach * math.sin(math.radians(a))))
    area("dorp", "village", "Gemberbroek", outline)
    area("brink", "park", "Brink", [(-27, 13), (0, 4), (30, 0), (21, 19), (4, 38), (-13, 26)])
    canal = [(x, 146 + 5 * math.sin(x / 95)) for x in range(-2600, 2601, 20)]
    area("vaart", "water", "Vaart", [(x, y - 5.5) for x, y in canal] + [(x, y + 5.5) for x, y in reversed(canal)])

    c.lots.append({"id": "kerk", "kind": "shopWithHomes", "faces": "brink-noord", "polygon": piece(c.seg_line["brink-noord"], -1, 11, 34, 45, 24)})
    lot("supermarkt", "store", "dorpsstraat-oost", piece(c.seg_line["dorpsstraat-oost"], -1, 8, 16, 42, 20), site="supermarkt")
    c.sites.append({"id": "supermarkt", "kind": "store", "name": "GemberMarket Gemberbroek", "node": "brink-oost", "lot": "supermarkt"})

    # Shops round the green, then houses two by two along the roads, thinning out towards the fields.
    def near(reach):
        return lambda p: c.inside(outline, p) and c.dist(p, (0, 15)) < reach

    green = ("brink-noord", "brink-links", "brink-rechts")
    for seg in green:
        rows("winkels", "shopWithHomes", [seg], side_away(seg, (0, 15)), 8, 12, longest=15, gap=4, shortest=9)
    for side in (-1, +1):
        for seg, k in (("dorpsstraat-west", 0), ("dorpsstraat-oost", 1), ("kerkweg", 2), ("vaartweg", 3)):
            rows("huizen", "terrace", [seg], side, 11, 10, within=near(230 if k < 2 else 150), longest=12, gap=9, shortest=10)
    write("village", "Gemberbroek")


def side_away(seg, centre):
    """The side of a segment (+1 right, -1 left, as rows_beside has it) that faces away from a point."""
    line = c.seg_line[seg]
    k = len(line) // 2
    p, q = line[k - 1], line[k]
    right = (-(q[1] - p[1]), q[0] - p[0])
    return 1 if right[0] * (p[0] - centre[0]) + right[1] * (p[1] - centre[1]) > 0 else -1


if __name__ == "__main__":
    village()
    start()
    city.draw()
    write("city", "Lindervoort")
