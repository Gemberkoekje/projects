"""The roll cage: a Dutch roll container (rolcontainer) as supermarkets use, 0.72 x 0.81 x 1.70 m.

Galvanised steel: a deck on four castors (swivelling at the front), wire mesh on three sides and open at the
front, with an orange GemberMarket tag on the back. Built from plain boxes so several can be on screen at
once (about 600 triangles empty).

Nodes (the Godot node names are the same):
- Cage: the container itself, its origin on the ground under the middle of the deck; the open side is its
  front (+Z in Godot, the model front).
- LoadAmbient, LoadChilled: two loads of goods, children of the cage: cartons and trays for ambient lines,
  crates of milk and yoghurt for chilled. Both are exported; the game shows one or neither.

    blender --background --factory-startup --python-exit-code 1 --python tools/blender/roll_cage.py -- --out game/art/models/roll-cage.glb
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gm_blender as gm  # noqa: E402

WIDTH = 0.72          # across the open front (X)
DEPTH = 0.81          # front to back (Y)
HEIGHT = 1.70
DECK = 0.16           # top of the deck
CASTOR = 0.055        # castor wheel radius
WIRE = 0.012
TUBE = 0.026


def palette():
    livery = gm.brand()
    p = gm.Palette()
    p.define("steel", "#B9BEC2", roughness=0.45, metallic=0.5)
    p.define("deck", "#8E9498", roughness=0.6, metallic=0.4)
    p.define("castor", "#2A2E31", roughness=0.9)
    p.define("brand-orange", livery["orange"], roughness=0.6)
    p.define("carton", "#B98B55", roughness=0.95)
    p.define("carton-dark", "#9C7346", roughness=0.95)
    p.define("pack-red", "#C8453A", roughness=0.8)
    p.define("pack-yellow", "#E9B949", roughness=0.8)
    p.define("pack-blue", "#3F6FA8", roughness=0.8)
    p.define("crate", "#3F7F4F", roughness=0.8)
    p.define("crate-blue", "#2F5F9A", roughness=0.8)
    p.define("milk", "#F2F0EA", roughness=0.7)
    p.define("brand-green", livery["green"], roughness=0.8)
    return p


def cage(colours):
    part = gm.Part()
    hx, hy = WIDTH / 2, DEPTH / 2
    # Deck and its rim.
    part.box((-hx, -hy, DECK - 0.04), (hx, hy, DECK), "deck", 0.008)
    # Castors: wheel and fork; swivelling ones (front, -Y) sit a little further in.
    for x in (-hx + 0.07, hx - 0.07):
        for y in (-hy + 0.09, hy - 0.07):
            part.cylinder((x, y, CASTOR), "x", CASTOR, 0.03, "castor", segments=8)
            part.box((x - 0.025, y - 0.02, CASTOR), (x + 0.025, y + 0.02, DECK - 0.04), "steel")
    # Corner posts and the top frame round the three meshed sides.
    for x in (-hx, hx - TUBE):
        for y in (-hy, hy - TUBE):
            part.box((x, y, DECK), (x + TUBE, y + TUBE, HEIGHT), "steel")
    part.box((-hx, hy - TUBE, HEIGHT - TUBE), (hx, hy, HEIGHT), "steel")
    for x in (-hx, hx - TUBE):
        part.box((x, -hy, HEIGHT - TUBE), (x + TUBE, hy, HEIGHT), "steel")
    # Wire mesh: horizontals at four heights, verticals between the posts.
    rows = [0.42, 0.72, 1.02, 1.32]
    for z in rows:
        part.box((-hx + TUBE, hy - TUBE / 2 - WIRE / 2, z), (hx - TUBE, hy - TUBE / 2 + WIRE / 2, z + WIRE), "steel")
        for x in (-hx, hx - TUBE):
            mid = x + TUBE / 2
            part.box((mid - WIRE / 2, -hy + TUBE, z), (mid + WIRE / 2, hy - TUBE, z + WIRE), "steel")
    for x in (-0.18, 0.0, 0.18):
        part.box((x - WIRE / 2, hy - TUBE / 2 - WIRE / 2, DECK), (x + WIRE / 2, hy - TUBE / 2 + WIRE / 2, HEIGHT - TUBE), "steel")
    for y in (-0.24, -0.08, 0.08, 0.24):
        for x in (-hx, hx - TUBE):
            mid = x + TUBE / 2
            part.box((mid - WIRE / 2, y - WIRE / 2, DECK), (mid + WIRE / 2, y + WIRE / 2, HEIGHT - TUBE), "steel")
    # The chain's tag on the back.
    part.box((-0.12, hy + 0.002, 1.12), (0.12, hy + 0.012, 1.26), "brand-orange")
    part.box((-0.10, hy + 0.012, 1.17), (0.10, hy + 0.016, 1.21), "brand-green")
    return part.build("Cage", colours)


def load(name, layers, parent, colours):
    """Goods stacked on the deck: each layer is (height, [(x0, x1, y0, y1, material), ...])."""
    part = gm.Part()
    z = DECK
    for height, items in layers:
        for x0, x1, y0, y1, material in items:
            part.box((x0, y0, z), (x1, y1, z + height - 0.01), material, 0.006)
        z += height
    return part.build(name, colours, parent=parent)


def main():
    out = gm.output_path()
    gm.reset()
    colours = palette()
    body = cage(colours)
    x0, x1 = -WIDTH / 2 + 0.035, WIDTH / 2 - 0.035
    y0, y1 = -DEPTH / 2 + 0.02, DEPTH / 2 - 0.035
    xm, ym = 0.0, 0.02
    load("LoadAmbient", [
        (0.34, [(x0, xm, y0, ym, "carton"), (xm, x1, y0, ym, "carton-dark"), (x0, x1, ym, y1, "carton")]),
        (0.30, [(x0, x1, y0, ym, "pack-red"), (x0, xm, ym, y1, "carton-dark"), (xm, x1, ym, y1, "carton")]),
        (0.34, [(x0, xm, y0, y1, "carton"), (xm, x1, y0, ym, "pack-yellow"), (xm, x1, ym, y1, "carton-dark")]),
        (0.28, [(x0, x1, y0, ym, "pack-blue"), (x0, x1, ym, y1, "carton")]),
    ], body, colours)
    load("LoadChilled", [
        (0.28, [(x0, xm, y0, ym, "crate-blue"), (xm, x1, y0, ym, "crate"), (x0, xm, ym, y1, "crate"), (xm, x1, ym, y1, "crate-blue")]),
        (0.28, [(x0, xm, y0, ym, "milk"), (xm, x1, y0, ym, "milk"), (x0, x1, ym, y1, "crate-blue")]),
        (0.28, [(x0, xm, y0, ym, "crate"), (xm, x1, y0, ym, "crate-blue"), (x0, xm, ym, y1, "milk"), (xm, x1, ym, y1, "crate")]),
        (0.28, [(x0, x1, y0, ym, "crate-blue"), (x0, xm, ym, y1, "crate"), (xm, x1, ym, y1, "milk")]),
    ], body, colours)
    print(f"roll cage: {gm.triangles()} triangles")
    gm.export(out)


main()
