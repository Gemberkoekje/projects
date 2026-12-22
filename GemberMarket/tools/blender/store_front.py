"""The GemberMarket store front: the ground floor of a store, as modules the building kit lines up.

Stores come in every lot width, so the front is a kit rather than one model (see BuildingKit in
game/world/Buildings/): an end pilaster at each end, display bays repeated across the front (two variants,
alternated, stretched a little to fit) and a door bay with an entrance canopy in the middle. Every module
carries its piece of the green fascia and the orange stripe above it, so the band runs unbroken whatever
the width. The kit adds the name in a Label3D (Space Grotesk Bold) on the fascia, the mark beside it and
a hanging sign at one end.

Each module is one object (one mesh) with its origin at its bottom-left corner on the wall's face: X runs
along the front to the right as seen from the street, -Y out towards the street (glTF and Godot: +Z, the
model front), Z up. The kit uses the meshes only, so the objects' positions here just keep them apart.
Height: 4.6 m, the store rule's ground floor (game/world/kit/buildings.json); the kit scales to fit.

    Pilaster   0.5 m wide     Bay, BayB   2.6 m wide     DoorBay   3.4 m wide, with the lobby behind it
    DoorLeaf   1.2 m wide, one sliding door; the kit places two behind the door bay's opening and slides them
    Logo       0.72 m mark, origin at its centre on the fascia's face
    BladeSign  a double-sided hanging sign, origin where its bracket meets the wall, sticking out along -Y

    blender --background --factory-startup --python-exit-code 1 --python tools/blender/store_front.py -- --out game/art/models/store-front.glb
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gm_blender as gm  # noqa: E402

HEIGHT = 4.6
RISER = 0.45          # top of the stall riser under the displays
TRANSOM = 3.30        # top of the displays
FASCIA = 3.50         # bottom of the fascia
STRIPE = 4.40         # bottom of the orange stripe; it runs to HEIGHT
FASCIA_OUT = 0.30     # how far the fascia stands out from the wall
PILASTER = 0.5
BAY = 2.6
DOOR = 3.4
POST = 0.12
LOBBY_HALF = 2.45     # half the lobby's width, behind the door bay and a piece of its neighbours
LOBBY_DEPTH = 2.60
LOBBY_HEIGHT = 2.75
LEAF = 1.20           # a sliding door's width; two overlap a little and fill the opening
LEAF_IN = 0.05        # how far behind the wall's face the doors slide
PRODUCTS = ["#C8453A", "#E9B949", "#3F6FA8", "#4F8F4A", "#F2F0EA", "#B98B55", "#8F3B52", "#E8772E", "#2F6F8F"]


def palette():
    livery = gm.brand()
    p = gm.Palette()
    p.define("brand-green", livery["green"], roughness=0.55)
    p.define("brand-orange", livery["orange"], roughness=0.55)
    p.define("white", "#F4F2EC", roughness=0.6)
    p.define("plinth", "#173F33", roughness=0.8)
    p.define("interior", "#EFE6D2", roughness=0.9)
    p.define("shelf", "#5A5F62", roughness=0.7)
    p.define("film", "#E4EAEC", roughness=0.6)
    p.define("glass", "#7F979B", roughness=0.2)    # light, so the entrance reads as glass, not a hole
    p.define("lobby-floor", "#B9B2A4", roughness=0.8)
    p.define("mat", "#3A3F42", roughness=0.95)
    p.define("bracket", "#26332D", roughness=0.6, metallic=0.3)
    for i, colour in enumerate(PRODUCTS):
        p.define(f"product-{i}", colour, roughness=0.8)
    return p


def band(part, width):
    """The module's piece of the fascia and the orange stripe above it."""
    part.box((0, -FASCIA_OUT, FASCIA), (width, 0, STRIPE), "brand-green")
    part.box((0, -FASCIA_OUT - 0.02, STRIPE), (width, 0, HEIGHT), "brand-orange")


def bay(name, seed, palette_, x):
    part = gm.Part()
    part.box((0, -0.16, 0), (POST, 0, FASCIA), "brand-green")
    part.box((POST, -0.12, 0), (BAY, 0, RISER), "plinth")
    part.box((POST, -0.17, RISER), (BAY, 0, RISER + 0.05), "brand-green")
    part.box((POST, -0.16, TRANSOM), (BAY, 0, FASCIA), "brand-green")
    # The lit shop behind the window: a back wall, three shelves of goods, and window film along the
    # bottom with the chain's stripe.
    part.box((POST, -0.02, RISER), (BAY, 0, TRANSOM), "interior")
    state = seed
    for shelf in (1.05, 1.70, 2.35):
        part.box((POST + 0.08, -0.12, shelf - 0.04), (BAY - 0.08, -0.02, shelf), "shelf")
        u = POST + 0.12
        while u < BAY - 0.2:
            state = (state * 1103515245 + 12345) % 2147483648
            width = 0.12 + (state % 7) * 0.025
            height = 0.16 + ((state >> 4) % 5) * 0.04
            colour = (state >> 8) % len(PRODUCTS)
            part.box((u, -0.11, shelf), (min(u + width, BAY - 0.12), -0.03, shelf + height), f"product-{colour}")
            u += width + 0.02
    part.box((POST, -0.125, RISER + 0.05), (BAY, -0.115, RISER + 0.62), "film")
    part.box((POST, -0.128, RISER + 0.50), (BAY, -0.118, RISER + 0.56), "brand-green")
    part.box((POST, -0.128, RISER + 0.56), (BAY, -0.118, RISER + 0.59), "brand-orange")
    band(part, BAY)
    return part.build(name, palette_, location=(x, 0, 0))


def door_bay(palette_, x):
    part = gm.Part()
    part.box((0, -0.16, 0), (POST, 0, FASCIA), "brand-green")
    # Panels beside the doors and the frame round them.
    part.box((POST, -0.10, 0), (0.45, 0, TRANSOM), "brand-green")
    part.box((DOOR - 0.45, -0.10, 0), (DOOR, 0, TRANSOM), "brand-green")
    part.box((0.45, -0.14, 0), (0.52, 0, 2.62), "brand-green")
    part.box((DOOR - 0.52, -0.14, 0), (DOOR - 0.45, 0, 2.62), "brand-green")
    part.box((0.45, -0.14, 2.52), (DOOR - 0.45, 0, 2.64), "brand-green")
    # The glass above the sliding doors. The doors are a module of their own (door_leaf), so they can open; behind
    # them is the lobby, for which the kit leaves a hole in the building's wall.
    part.box((0.45, -0.06, 2.64), (DOOR - 0.45, 0, TRANSOM), "glass")
    lobby(part)
    part.box((0, -0.16, TRANSOM), (DOOR, 0, FASCIA), "brand-green")
    # Entrance canopy, green with an orange edge, and a mat on the pavement.
    part.box((0.25, -1.30, 2.92), (DOOR - 0.25, 0, 3.04), "brand-green", 0.02)
    part.box((0.25, -1.34, 2.86), (DOOR - 0.25, -1.26, 3.06), "brand-orange", 0.01)
    part.box((0.60, -1.05, 0.0), (DOOR - 0.60, -0.06, 0.05), "mat", 0.01)
    band(part, DOOR)
    return part.build("DoorBay", palette_, location=(x, 0, 0))


def lobby(part):
    """The entrance hall behind the sliding doors: wider than the opening, so the open doors slide out of sight."""
    x0, x1 = DOOR / 2 - LOBBY_HALF, DOOR / 2 + LOBBY_HALF
    wall = 0.04
    part.box((x0, 0.0, -0.02), (x1, LOBBY_DEPTH, 0.03), "lobby-floor")
    part.box((x0, 0.0, LOBBY_HEIGHT), (x1, LOBBY_DEPTH, LOBBY_HEIGHT + wall), "white")
    for a in (x0, x1 - wall):
        part.box((a, 0.0, 0.0), (a + wall, LOBBY_DEPTH, LOBBY_HEIGHT), "interior")
    part.box((x0, LOBBY_DEPTH - wall, 0.0), (x1, LOBBY_DEPTH, LOBBY_HEIGHT), "interior")
    # The way on into the shop, and a rack of goods on either side of it.
    part.box((DOOR / 2 - 0.75, LOBBY_DEPTH - wall - 0.02, 0.0), (DOOR / 2 + 0.75, LOBBY_DEPTH - wall, 2.2), "shelf")
    state = 5
    for a, b in ((DOOR / 2 - 1.95, DOOR / 2 - 0.85), (DOOR / 2 + 0.85, DOOR / 2 + 1.95)):
        for shelf in (0.35, 0.90, 1.45):
            part.box((a, LOBBY_DEPTH - 0.45, shelf - 0.04), (b, LOBBY_DEPTH - wall, shelf), "shelf")
            u = a + 0.03
            while u < b - 0.16:
                state = (state * 1103515245 + 12345) % 2147483648
                width = 0.14 + (state % 5) * 0.03
                height = 0.18 + ((state >> 4) % 5) * 0.04
                part.box((u, LOBBY_DEPTH - 0.42, shelf), (min(u + width, b - 0.02), LOBBY_DEPTH - 0.10, shelf + height), f"product-{(state >> 8) % len(PRODUCTS)}")
                u += width + 0.02


def door_leaf(palette_, x):
    """One of the two sliding doors, its origin at its bottom-left corner; the kit places it twice and slides it."""
    part = gm.Part()
    part.box((0, LEAF_IN, 0.02), (LEAF, LEAF_IN + 0.03, 2.50), "glass")
    for x0, x1 in ((0, 0.05), (LEAF - 0.05, LEAF)):
        part.box((x0, LEAF_IN - 0.01, 0.02), (x1, LEAF_IN + 0.04, 2.50), "brand-green")
    for z0, z1 in ((0.02, 0.12), (2.42, 2.50)):
        part.box((0, LEAF_IN - 0.01, z0), (LEAF, LEAF_IN + 0.04, z1), "brand-green")
    return part.build("DoorLeaf", palette_, location=(x, 0, 0))


def pilaster(palette_, x):
    part = gm.Part()
    part.box((0, -0.20, RISER), (PILASTER, 0, FASCIA), "brand-green", 0.02)
    part.box((0, -0.22, 0), (PILASTER, 0, RISER), "plinth", 0.02)
    band(part, PILASTER)
    return part.build("Pilaster", palette_, location=(x, 0, 0))


def mark(palette_, x):
    part = gm.Part()
    gm.logo(part, gm.Plane((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)), 0.72, 0.03)
    return part.build("Logo", palette_, location=(x, 0, 2.0))


def blade_sign(palette_, x):
    part = gm.Part()
    part.box((-0.07, -0.03, 0), (0.07, 0, 0.95), "bracket")
    part.box((-0.025, -1.02, 0.86), (0.025, -0.03, 0.91), "bracket")
    for y in (-0.30, -0.80):
        part.box((-0.01, y - 0.01, 0.75), (0.01, y + 0.01, 0.86), "bracket")
    for side in (1, -1):
        plane = gm.Plane((0, -0.55, 0.36), (0, side, 0), (0, 0, 1), (side, 0, 0))
        gm.logo(part, plane, 0.80, 0.03)
    return part.build("BladeSign", palette_, location=(x, 0, 0))


def main():
    out = gm.output_path()
    gm.reset()
    colours = palette()
    pilaster(colours, 0.0)
    bay("Bay", 7, colours, 1.0)
    bay("BayB", 23, colours, 4.0)
    door_bay(colours, 7.0)
    mark(colours, 11.5)
    blade_sign(colours, 13.0)
    door_leaf(colours, 15.0)
    print(f"store front: {gm.triangles()} triangles")
    gm.export(out)


main()
