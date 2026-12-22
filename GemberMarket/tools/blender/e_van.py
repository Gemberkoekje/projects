"""The e-van: GemberMarket's small electric delivery van (size class S, zero-emission), in livery.

A short-wheelbase high-roof panel van: 4.96 m long, 2.02 m wide (2.30 m over the mirrors) and 2.45 m
tall, so Dutch roll containers (0.72 x 0.81 x 1.70 m) stand upright in its 2.8 m cargo hold: four ahead of
the rear wheel arches, two abreast, and one between them. Orange with a green band low on the sides, as in
the design canvas's van; the name and the mark on both sides and the mark on the roof, so it is easy to spot
from the street camera.
Electric: a closed grille and no exhaust.

Nodes, for W3 to animate (the Godot node names are the same):
- Body: the van. Its rear doors are its children, so they move with it.
- DoorRearLeft, DoorRearRight: origins on their hinges at the rear corners. Turning a door about its local
  up axis opens it outwards: the left door by a negative angle, the right door by a positive one, up to
  about 260 degrees, where it lies along the side.
- TailLift: the platform that carries roll cages between the hold's floor and the street; a child of the Body.
  Its origin is on its top face, in the middle of its edge at the van; it reaches 1.35 m backwards from
  there. Built in place at the height of the hold's floor. Stowed, it lies under the body between the rear
  wheels.
- WheelFrontLeft, WheelFrontRight, WheelRearLeft, WheelRearRight: origins at the wheel centres. Turning a
  wheel about its local X axis by a positive angle rolls the van forwards (radius 0.34 m).
Left and right are the driver's; the left side is +X.

    blender --background --factory-startup --python-exit-code 1 --python tools/blender/e_van.py -- --out game/art/models/e-van.glb
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gm_blender as gm  # noqa: E402

HALF = 1.01          # half the body's width
BOTTOM = 0.30        # underside of the body
ROOF = 2.45
FRONT = -2.44        # nose (the bumper reaches 2.48)
REAR = 2.48
FRONT_AXLE = -1.45
REAR_AXLE = 1.55
WHEEL = 0.34         # wheel radius
TYRE = 0.22          # tyre width
TRACK = 0.92         # wheel centre from the middle; the tyre's outer face is just proud of the side
ARCH = 0.43          # wheel well radius
HINGE = 1.016        # rear door hinges, just outside the sides
DOOR_BOTTOM = 0.52
DOOR_TOP = 2.40
SIDE = HALF + 0.001  # where decals on the sides start

# Cargo hold: inside the body from the bulkhead to the rear opening.
HOLD_HALF = 0.88
HOLD_FLOOR = 0.55
HOLD_ROOF = 2.30
BULKHEAD = -0.40

# Tail lift: narrow enough to slide in between the rear wheels.
LIFT_HALF = 0.78
LIFT_LENGTH = 1.35
LIFT_EDGE = 2.58     # its edge at the van, just behind the bumper


def palette():
    livery = gm.brand()
    p = gm.Palette()
    p.define("body", livery["orange"], roughness=0.5)
    p.define("brand-green", livery["green"], roughness=0.55)
    p.define("white", "#F4F2EC", roughness=0.6)
    p.define("trim", "#23292D", roughness=0.8)
    p.define("well", "#15191B", roughness=0.95)
    p.define("glass", "#2B383F", roughness=0.15, metallic=0.2)
    p.define("tyre", "#1E2326", roughness=0.95)
    p.define("rim", "#C4C8CB", roughness=0.45, metallic=0.3)
    p.define("hub", "#5D6468", roughness=0.6)
    p.define("headlight", "#F3EFE2", roughness=0.2)
    p.define("tail", "#C0392B", roughness=0.3)
    p.define("indicator", "#E8A33D", roughness=0.3)
    p.define("plate", "#F2C21B", roughness=0.6)
    p.define("lining", "#D6CCB6", roughness=0.9)
    p.define("floor", "#4B4F52", roughness=0.95)
    p.define("lift", "#A9AFB3", roughness=0.5, metallic=0.4)
    p.define("lift-rib", "#7D8488", roughness=0.6, metallic=0.4)
    return p


def ring(y, bottom, top, half, chamfer):
    """A cross-section of the body at y: a rectangle with its top and bottom edges chamfered."""
    b = 0.05
    return [(half - b, y, bottom), (half, y, bottom + b), (half, y, top - chamfer), (half - chamfer, y, top),
            (-half + chamfer, y, top), (-half, y, top - chamfer), (-half, y, bottom + b), (-half + b, y, bottom)]


def hold_ring(y):
    """A cross-section of the cargo hold, point for point like ring()."""
    c = 0.02
    return [(HOLD_HALF - c, y, HOLD_FLOOR), (HOLD_HALF, y, HOLD_FLOOR + c), (HOLD_HALF, y, HOLD_ROOF - c),
            (HOLD_HALF - c, y, HOLD_ROOF), (-HOLD_HALF + c, y, HOLD_ROOF), (-HOLD_HALF, y, HOLD_ROOF - c),
            (-HOLD_HALF, y, HOLD_FLOOR + c), (-HOLD_HALF + c, y, HOLD_FLOOR)]


def shell(part):
    """The body: lofted from the nose to the rear, with the cargo hold open at the back."""
    # (y, bottom, top, half width, chamfer of the top edges)
    stations = [
        (FRONT, 0.36, 0.80, 0.90, 0.05),
        (-2.38, BOTTOM, 0.98, 0.97, 0.06),
        (-2.22, BOTTOM, 1.06, 1.00, 0.07),
        (-1.62, BOTTOM, 1.16, HALF, 0.08),    # foot of the windscreen
        (-0.98, BOTTOM, 2.04, HALF, 0.09),    # top of the windscreen
        (-0.74, BOTTOM, 2.37, HALF, 0.10),
        (-0.52, BOTTOM, ROOF, HALF, 0.10),
        (REAR, BOTTOM, ROOF, HALF, 0.10),
    ]
    outer = [ring(*s) for s in stations]
    body = ["trim", "body", "body", "body", "body", "body", "trim", "trim"]
    base = part.loft(outer, body, cap_first=True, cap_last=False)
    inner = [hold_ring(REAR), hold_ring(BULKHEAD)]
    hold = ["floor", "lining", "lining", "lining", "lining", "lining", "floor", "floor"]
    inner_base = part.loft(inner, hold, cap_first=False, cap_last=True)
    part.bridge(base + (len(outer) - 1) * 8, inner_base, 8, "trim")
    # Wheel housings inside the hold, over the rear wheels.
    for side in (1, -1):
        part.box((side * 0.66 if side > 0 else -HOLD_HALF - 0.01, REAR_AXLE - 0.45, HOLD_FLOOR - 0.05),
                 (HOLD_HALF + 0.01 if side > 0 else -0.66, REAR_AXLE + 0.45, 0.86), "lining", 0.03)


def side_plane(side, offset=0.0):
    """The plane of one side: a runs from the front to the back on the left (+X) side, back to front on the right."""
    x = side * (SIDE + offset)
    return gm.Plane((x, 0, 0), (0, side, 0), (0, 0, 1), (side, 0, 0))


def arch_outline(axle, radius, bottom=BOTTOM + 0.01, steps=14):
    """The top of a wheel arch on a side, as (y, z) points from front to back above `bottom`."""
    lift = math.asin(max(-1.0, min(1.0, (bottom - WHEEL) / radius)))
    points = []
    for i in range(steps + 1):
        angle = math.pi - lift + (2 * lift - math.pi) * i / steps
        points.append((axle + radius * math.cos(angle), WHEEL + radius * math.sin(angle)))
    return points


def band_between(z0, z1, start, end, start_arch, end_arch, radius):
    """A band along a side from y=start to y=end, cut round wheel arches at either end."""
    def edge(axle, z, sign):
        return axle + sign * math.sqrt(max(0.0, radius ** 2 - (z - WHEEL) ** 2))

    zs = [z0 + (z1 - z0) * i / 4 for i in range(5)]
    left = [(edge(start_arch, z, 1) if start_arch is not None else start, z) for z in zs]
    right = [(edge(end_arch, z, -1) if end_arch is not None else end, z) for z in reversed(zs)]
    return left + right


def sides(part, font):
    for side in (1, -1):
        def flat(points, n0, n1, material):
            # Points are (y, z) along the side; the plane's a axis runs along y times side.
            part.prism(side_plane(side), [(side * y, z) for y, z in points], n0, n1, material)

        # Wheel wells and their trims.
        for axle in (FRONT_AXLE, REAR_AXLE):
            well = arch_outline(axle, ARCH)
            flat(well, 0.0, 0.003, "well")
            outer = arch_outline(axle, ARCH + 0.06)
            flat(outer + list(reversed(well)), 0.0, 0.007, "trim")

        # Sill and green band, between the arches.
        spans = [(-2.18, FRONT_AXLE - 0.49, None, FRONT_AXLE), (FRONT_AXLE + 0.49, REAR_AXLE - 0.49, FRONT_AXLE, REAR_AXLE),
                 (REAR_AXLE + 0.49, REAR - 0.02, REAR_AXLE, None)]
        for start, end, start_arch, end_arch in spans:
            flat(band_between(BOTTOM + 0.04, 0.42, start, end, start_arch, end_arch, ARCH + 0.06), 0.0, 0.005, "trim")
            flat(band_between(0.42, 0.70, start, end, start_arch, end_arch, ARCH + 0.06), 0.0, 0.005, "brand-green")

        # Cab door window, below the A-pillar's slope.
        flat([(-1.44, 1.22), (-0.62, 1.22), (-0.62, 1.96), (-0.90, 1.96)], 0.0, 0.006, "glass")
        # Panel lines: the cab door's back edge; on the right (kerb) side, the sliding door.
        lines = [(-0.52, 0.40, 2.02)]
        if side < 0:
            lines += [(-0.40, 0.40, 2.28), (0.86, 0.40, 2.28)]
        for y, z0, z1 in lines:
            flat([(y - 0.01, z0), (y + 0.01, z0), (y + 0.01, z1), (y - 0.01, z1)], 0.0, 0.004, "trim")
        # Door handle.
        flat([(-0.78, 1.08), (-0.62, 1.08), (-0.62, 1.12), (-0.78, 1.12)], 0.0, 0.02, "trim")

        # The mark on the cab door and the name along the cargo hold, reading front to back on the left
        # and back to front on the right, as lettering on a vehicle does.
        gm.logo(part, gm.Plane(side_plane(side, 0.004).at(side * -1.02, 0.98), (0, side, 0), (0, 0, 1), (side, 0, 0)), 0.42, 0.006,
                ("brand-green", "body", "white"))
        name = gm.Plane(side_plane(side).at(side * 0.98, 1.36), (0, side, 0), (0, 0, 1), (side, 0, 0))
        part.text("GemberMarket", font, 0.50, name, "brand-green")

        # Mirror on an arm by the windscreen's foot.
        x0, x1 = (HALF - 0.02, HALF + 0.12) if side > 0 else (-HALF - 0.12, -HALF + 0.02)
        part.box((x0, -1.53, 1.36), (x1, -1.47, 1.41), "trim")
        x0, x1 = (HALF + 0.08, HALF + 0.15) if side > 0 else (-HALF - 0.15, -HALF - 0.08)
        part.box((x0, -1.56, 1.24), (x1, -1.44, 1.56), "trim", 0.02)
        # Indicator on the front wing.
        x0, x1 = (HALF - 0.005, HALF + 0.01) if side > 0 else (-HALF - 0.01, -HALF + 0.005)
        part.box((x0, -2.10, 0.86), (x1, -2.00, 0.90), "indicator")


def front(part):
    # Windscreen on the slope between the windscreen's foot and top.
    foot, top = (-1.62, 1.16), (-0.98, 2.04)
    along = (top[0] - foot[0], top[1] - foot[1])
    length = math.hypot(*along)
    plane = gm.Plane((0, foot[0], foot[1]), (1, 0, 0), (0, along[0], along[1]), (0, -along[1], along[0]))
    part.prism(plane, [(-0.84, 0.05), (0.84, 0.05), (0.80, length - 0.05), (-0.80, length - 0.05)], 0.0, 0.008, "glass")
    # Bumper, closed grille, lights and the yellow plate.
    part.box((-0.99, -2.50, BOTTOM), (0.99, -2.30, 0.60), "trim", 0.04)
    part.box((-0.50, -2.455, 0.63), (0.50, -2.40, 0.74), "trim", 0.01)
    for side in (1, -1):
        x0, x1 = sorted((side * 0.58, side * 0.86))
        part.box((x0, -2.452, 0.64), (x1, -2.38, 0.77), "headlight", 0.015)
        x0, x1 = sorted((side * 0.86, side * 0.95))
        part.box((x0, -2.43, 0.64), (x1, -2.36, 0.77), "indicator", 0.01)
    part.box((-0.26, -2.515, 0.38), (0.26, -2.495, 0.49), "plate")
    # The mark on the nose.
    gm.logo(part, gm.Plane((0, -2.442, 0.69), (1, 0, 0), (0, 0, 1), (0, -1, 0)), 0.11, 0.006, ("brand-green", "body", "white"))


def rear(part):
    # Bumper with the lights at its corners and the plate in the middle.
    part.box((-1.0, 2.40, BOTTOM), (1.0, 2.56, DOOR_BOTTOM - 0.01), "trim", 0.03)
    for side in (1, -1):
        x0, x1 = sorted((side * 0.70, side * 0.97))
        part.box((x0, 2.55, 0.42), (x1, 2.57, 0.50), "tail")
        x0, x1 = sorted((side * 0.58, side * 0.70))
        part.box((x0, 2.55, 0.42), (x1, 2.57, 0.50), "indicator")
    part.box((-0.26, 2.555, 0.32), (0.26, 2.575, 0.41), "plate")


def roof(part):
    # The mark, large, so the van is easy to pick out from above.
    gm.logo(part, gm.Plane((0, 1.05, ROOF), (-1, 0, 0), (0, -1, 0), (0, 0, 1)), 1.15, 0.012, ("brand-green", "body", "white"))


def door(side, palette, body):
    """A rear door, its origin on the hinge: it reaches from the hinge to the middle of the van."""
    part = gm.Part()
    width = HINGE - 0.004
    # Door-local coordinates: x towards the middle is -side, y backwards is +, z up; the outer face at y=0.
    plane = gm.Plane((0, 0, 0), (-side, 0, 0), (0, 0, 1), (0, 1, 0))
    outline = [(0.0, DOOR_BOTTOM), (width, DOOR_BOTTOM), (width, DOOR_TOP), (0.09, DOOR_TOP), (0.0, DOOR_TOP - 0.09)]
    part.prism(plane, outline, -0.06, 0.0, "body")
    part.prism(plane, [(0.16, 1.55), (width - 0.12, 1.55), (width - 0.12, 2.18), (0.16, 2.18)], 0.0, 0.006, "glass")
    part.prism(plane, [(0.0, DOOR_BOTTOM), (width, DOOR_BOTTOM), (width, 0.66), (0.0, 0.66)], 0.0, 0.004, "brand-green")
    if side < 0:
        part.prism(plane, [(width - 0.16, 1.20), (width - 0.04, 1.20), (width - 0.04, 1.24), (width - 0.16, 1.24)], 0.0, 0.02, "trim")
    name = "DoorRearLeft" if side > 0 else "DoorRearRight"
    return part.build(name, palette, parent=body, location=(side * HINGE, REAR + 0.02, 0.0))


def tail_lift(palette, body):
    """The tail lift's platform, its origin on its top face at the edge nearest the van."""
    part = gm.Part()
    half, length, thick = LIFT_HALF, LIFT_LENGTH, 0.05
    part.box((-half, 0.0, -thick), (half, length, 0.0), "lift", 0.008)
    # Ribs across, so that it doesn't look like a sheet; a yellow edge at the back.
    for i in range(1, 6):
        y = length * i / 6
        part.box((-half + 0.06, y - 0.015, 0.0), (half - 0.06, y + 0.015, 0.006), "lift-rib")
    part.box((-half, length, -thick), (half, length + 0.03, 0.004), "plate")
    # The arms that carry it, under the platform.
    for x in (-half + 0.12, half - 0.12):
        part.box((x - 0.035, -0.30, -thick - 0.05), (x + 0.035, length * 0.6, -thick), "trim")
    return part.build("TailLift", palette, parent=body, location=(0.0, LIFT_EDGE, HOLD_FLOOR))


def wheel(name, side, axle, palette):
    """A wheel, its origin at the centre: tyre, rim and hub on the outer face."""
    part = gm.Part()
    part.cylinder((0, 0, 0), "x", WHEEL, TYRE, "tyre", segments=18)
    part.cylinder((0, 0, 0), "x", WHEEL - 0.05, TYRE + 0.012, "tyre", segments=18)
    face = side * (TYRE / 2 + 0.006)
    part.cylinder((face, 0, 0), "x", 0.20, 0.016, "rim", segments=12)
    part.cylinder((face + side * 0.01, 0, 0), "x", 0.07, 0.016, "hub", segments=8)
    return part.build(name, palette, location=(side * TRACK, axle, WHEEL))


def main():
    out = gm.output_path()
    gm.reset()
    colours = palette()
    font = gm.font_path("SpaceGrotesk/SpaceGrotesk-Bold.ttf")
    part = gm.Part()
    shell(part)
    sides(part, font)
    front(part)
    rear(part)
    roof(part)
    body = part.build("Body", colours)
    for side in (1, -1):
        door(side, colours, body)
    tail_lift(colours, body)
    wheel("WheelFrontLeft", 1, FRONT_AXLE, colours)
    wheel("WheelFrontRight", -1, FRONT_AXLE, colours)
    wheel("WheelRearLeft", 1, REAR_AXLE, colours)
    wheel("WheelRearRight", -1, REAR_AXLE, colours)
    print(f"e-van: {gm.triangles()} triangles")
    gm.export(out)


main()
